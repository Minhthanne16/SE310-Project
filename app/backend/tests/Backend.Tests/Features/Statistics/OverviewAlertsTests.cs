using Backend.Application;
using Backend.Application.Common.Storage;
using Backend.Application.Statistics;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Notifications;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// PDR-079 (P3): khối Cần xử lý thêm nộp trễ, lệch điểm; thẻ đợt có số đã có điểm / có lệch thật;
// dòng nhắc có Action để Trang chủ gọi endpoint nhắc đã có (PDR-077).
public sealed class OverviewAlertsTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    public OverviewAlertsTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        services.AddScoped<ICouncilRepository, CouncilRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddSingleton<IDocumentStorage>(new InMemoryAvatarStorage());
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<OverviewStatisticsDto> Overview()
    {
        using var scope = _provider.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetOverviewStatisticsQuery());
        Assert.Equal(TopicResultStatus.Ok, result.Status);
        return result.Response.Data!;
    }

    private Task<int> SetStatus(Guid topicId, TopicStatus status) => Read(async db =>
    {
        (await db.ThesisTopics.SingleAsync(t => t.Id == topicId)).Status = status;
        return await db.SaveChangesAsync();
    });

    // Thêm một phiên bản nộp của chặng `kind`, đặt cờ trễ và đã nhận xét hay chưa.
    private Task<int> Submit(ScoreWorkflowTests.TopicInfo t, SubmissionKind kind, bool late, bool reviewed) => Read(async db =>
    {
        var id = await ScoreWorkflowTests.AddSubmission(db, t.Id, kind, t.Students[0]);
        var row = await db.TopicSubmissions.SingleAsync(s => s.Id == id);
        row.Late = late;
        row.ReviewedAt = reviewed ? new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc) : null;
        return await db.SaveChangesAsync();
    });

    [Fact]
    public async Task AlertsCountLateUnreviewedSubmissionsAndDeviationsAndCardsGetRealNumbers()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var topics = new List<ScoreWorkflowTests.TopicInfo>();
        for (var i = 0; i < 6; i++) topics.Add(await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false)));
        await SetStatus(topics[0].Id, TopicStatus.Deviation);
        await SetStatus(topics[1].Id, TopicStatus.Graded);
        await SetStatus(topics[2].Id, TopicStatus.Confirmed);
        // Đề tài 4: bản giữa kỳ mới nhất nộp trễ, chưa nhận xét → tính.
        await Submit(topics[3], SubmissionKind.Midterm, late: false, reviewed: true);
        await Submit(topics[3], SubmissionKind.Midterm, late: true, reviewed: false);
        // Đề tài 5: bản trễ cũ đã có bản mới đúng hạn → không tính.
        await Submit(topics[4], SubmissionKind.Final, late: true, reviewed: false);
        await Submit(topics[4], SubmissionKind.Final, late: false, reviewed: false);
        // Đề tài 6: bản trễ đã được GVHD nhận xét → không tính.
        await Submit(topics[5], SubmissionKind.Outline, late: true, reviewed: true);
        // Một sinh viên của đợt chưa có nhóm → dòng nhắc có Action.
        var lonely = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Student, $"SVL{Guid.NewGuid():N}"[..12]));
        await Read(db =>
        {
            db.RoundParticipants.Add(new RoundParticipant { RoundId = w.RoundId, UserId = lonely, Kind = ParticipantKind.Student });
            return db.SaveChangesAsync();
        });

        var data = await Overview();

        var card = data.Rounds.Single(r => r.RoundId == w.RoundId);
        Assert.Equal(3, card.TopicsScored);
        Assert.Equal(1, card.TopicsWithDeviation);
        var alerts = data.Alerts.Where(a => a.RoundId == w.RoundId).ToList();
        var late = Assert.Single(alerts, a => a.Kind == AttentionAlertKinds.LateSubmissions);
        Assert.Equal(1, late.Count);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=de-tai&loc=nop-tre", late.Target);
        Assert.Null(late.Action);
        var deviation = Assert.Single(alerts, a => a.Kind == AttentionAlertKinds.ScoreDeviation);
        Assert.Equal(1, deviation.Count);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=de-tai&loc=lech-diem", deviation.Target);
        var students = Assert.Single(alerts, a => a.Kind == AttentionAlertKinds.StudentsWithoutGroup);
        Assert.Equal(AttentionAlertActions.RemindStudents, students.Action);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=sinh-vien&loc=chua-co-de-tai", students.Target);
        Assert.All(alerts.Where(a => a.Kind == AttentionAlertKinds.LecturerBelowMin),
            a => Assert.Equal(AttentionAlertActions.RemindLecturers, a.Action));
        Assert.DoesNotContain(alerts, a => a.Kind == AttentionAlertKinds.ReservationExpiring);
        // Cùng cờ cho bộ lọc loc=nop-tre ở tab Đề tài: chỉ đề tài 4.
        using (var scope = _provider.CreateScope())
        {
            var list = (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!;
            Assert.Equal([topics[3].Id], list.Items.Where(t => t.LateUnreviewed).Select(t => t.Id));
        }

        // GVHD nhận xét bản trễ, đề tài hết lệch: hai dòng tự hết.
        await Read(async db =>
        {
            foreach (var s in db.TopicSubmissions.Where(s => s.TopicId == topics[3].Id && s.Late))
                s.ReviewedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            return await db.SaveChangesAsync();
        });
        await SetStatus(topics[0].Id, TopicStatus.Graded);
        var after = await Overview();
        Assert.DoesNotContain(after.Alerts, a => a.RoundId == w.RoundId
            && a.Kind is AttentionAlertKinds.LateSubmissions or AttentionAlertKinds.ScoreDeviation);
        Assert.Equal(0, after.Rounds.Single(r => r.RoundId == w.RoundId).TopicsWithDeviation);
    }

    [Fact]
    public async Task DraftRoundsGetNumbersButNoAlerts()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await SetStatus(t.Id, TopicStatus.Deviation);
        await Submit(t, SubmissionKind.Midterm, late: true, reviewed: false);
        await Read(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).Status = RoundStatus.Draft;
            return await db.SaveChangesAsync();
        });

        var data = await Overview();

        Assert.Equal(1, data.Rounds.Single(r => r.RoundId == w.RoundId).TopicsWithDeviation);
        Assert.DoesNotContain(data.Alerts, a => a.RoundId == w.RoundId);
    }

    // Ghi một dòng lịch sử với thời điểm UTC cụ thể.
    private Task<int> History(Guid topicId, Guid? actor, string category, string action, DateTime at) => Read(db =>
    {
        db.TopicHistoryEntries.Add(new TopicHistoryEntry { TopicId = topicId, ActorUserId = actor, Category = category, Action = action, CreatedAt = at });
        return db.SaveChangesAsync();
    });

    private static DateTime Utc(int month, int day, int hour) => new(2026, month, day, hour, 0, 0, DateTimeKind.Utc);

    // PDR-079 (P4), OQ-041(a): tạm bốn loại, giữ 7 ngày, tối đa 10 dòng, mới nhất trước.
    [Fact]
    public async Task FeedListsTheFourEventKindsOfTheLastSevenDaysNewestFirst()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t = new List<ScoreWorkflowTests.TopicInfo>();
        for (var i = 0; i < 5; i++) t.Add(await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false)));
        // GV A gửi hai đề tài cùng ngày (gom một dòng); bản ghi 10 ngày trước không tính.
        await History(t[0].Id, w.A, TopicHistoryCategories.Status, TopicHistoryActions.LecturerSubmitted, Utc(11, 30, 1));
        await History(t[1].Id, w.A, TopicHistoryCategories.Status, TopicHistoryActions.LecturerSubmitted, Utc(11, 30, 2));
        await History(t[4].Id, w.B, TopicHistoryCategories.Status, TopicHistoryActions.LecturerSubmitted, Utc(11, 20, 2));
        await History(t[2].Id, w.B, TopicHistoryCategories.Status, TopicHistoryActions.ProposalRejected, Utc(11, 30, 4));
        await History(t[3].Id, t[3].Students[0], TopicHistoryCategories.Group, TopicHistoryActions.RegistrationCancelled, Utc(11, 29, 5));
        // Đề tài 5 đủ điểm (Đã cho điểm): dòng lấy thời điểm phiếu cuối, không theo 7 ngày.
        await SetStatus(t[4].Id, TopicStatus.Graded);
        await History(t[4].Id, w.D, TopicHistoryCategories.Score, "Nhập điểm TKHĐ", Utc(11, 30, 6));
        // Hành động khác không vào khối này.
        await History(t[0].Id, w.A, TopicHistoryCategories.Status, "Sửa đề tài", Utc(11, 30, 7));

        var feed = (await Overview()).Feed.Where(f => f.RoundId == w.RoundId).ToList();

        Assert.Equal(
            [OverviewFeedKinds.ScoresComplete, OverviewFeedKinds.ProposalRejected, OverviewFeedKinds.LecturerSubmitted, OverviewFeedKinds.RegistrationCancelled],
            feed.Select(f => f.Kind));
        Assert.EndsWith("đã nhập đủ điểm, sẵn sàng xác nhận", feed[0].Text);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=de-tai&topic={t[4].Id}", feed[0].Target);
        Assert.Equal(Utc(11, 30, 6), feed[0].At);
        Assert.Contains("bị GV Phản biện từ chối", feed[1].Text);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=sinh-vien", feed[1].Target);
        Assert.Equal("GV Hướng dẫn đã gửi 2 đề tài", feed[2].Text);
        Assert.Null(feed[2].TopicId);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=de-tai", feed[2].Target);
        Assert.Equal(t[3].Id, feed[3].TopicId);
        Assert.EndsWith("hủy ghi danh", feed[3].Text);

        // Giáo vụ xác nhận thì dòng "đủ điểm" biến mất; quá 7 ngày thì các dòng lịch sử hết.
        await SetStatus(t[4].Id, TopicStatus.Confirmed);
        _clock.Advance(TimeSpan.FromDays(8));
        Assert.DoesNotContain((await Overview()).Feed, f => f.RoundId == w.RoundId);
    }

    [Fact]
    public async Task FeedKeepsAtMostTenRowsAndSkipsDraftRounds()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        for (var i = 0; i < 12; i++)
        {
            var topic = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
            await History(topic.Id, topic.Students[0], TopicHistoryCategories.Group, TopicHistoryActions.RegistrationCancelled, Utc(11, 30, i));
        }

        var feed = (await Overview()).Feed;
        Assert.Equal(GetOverviewStatisticsHandler.FeedLimit, feed.Count);
        Assert.Equal(feed.OrderByDescending(f => f.At).Select(f => f.At), feed.Select(f => f.At));

        await Read(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).Status = RoundStatus.Draft;
            return await db.SaveChangesAsync();
        });
        Assert.Empty((await Overview()).Feed);
    }
}
