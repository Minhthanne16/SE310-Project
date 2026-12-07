using Backend.Application;
using Backend.Application.Common.Storage;
using Backend.Application.Rounds;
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

// PDR-079 (P8): "Đề tài đang hướng dẫn", side panel, huy hiệu Mới; quyền HTTP ở TopicApiTests.SupervisedTopicsOverHttp.
public sealed class SupervisedTopicsTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    public SupervisedTopicsTests()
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

    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private Task<int> Event(Guid topicId, Guid actor, string category, string action, DateTime at) => Read(db =>
    {
        db.TopicHistoryEntries.Add(new TopicHistoryEntry { TopicId = topicId, ActorUserId = actor, Category = category, Action = action, CreatedAt = at });
        return db.SaveChangesAsync();
    });

    private static DateTime Utc(int month, int day, int hour) => new(2026, month, day, hour, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ListsOnlyOwnTopicsWithStagesUnseenCountAndOpenRequests()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var mine = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 2, finalReport: false));
        var other = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await Read(async db =>
        {
            var second = await db.ThesisTopics.SingleAsync(t => t.Id == other.Id);
            second.ReviewerId = w.E;
            second.SupervisorId = w.B;
            return await db.SaveChangesAsync();
        });
        // Đề cương đúng hạn, giữa kỳ nộp trễ; cuối kỳ chưa nộp; khóa luận chưa mở (Chốt bản cuối từ 10/12).
        await Read(async db =>
        {
            await ScoreWorkflowTests.AddSubmission(db, mine.Id, SubmissionKind.Outline, mine.Students[0]);
            var mid = await ScoreWorkflowTests.AddSubmission(db, mine.Id, SubmissionKind.Midterm, mine.Students[0]);
            (await db.TopicSubmissions.SingleAsync(s => s.Id == mid)).Late = true;
            db.RevisionRequests.Add(new RevisionRequest { TopicId = mine.Id, Kind = SubmissionKind.Midterm, Content = "Bổ sung sơ đồ", CreatedById = w.A, RaisedOnSubmissionId = mid });
            db.RevisionRequests.Add(new RevisionRequest { TopicId = mine.Id, Kind = SubmissionKind.Outline, Content = "Đã xong", CreatedById = w.A, RaisedOnSubmissionId = mid, ResolvedAt = Utc(11, 1, 1) });
            return await db.SaveChangesAsync();
        });
        await Event(mine.Id, mine.Students[0], TopicHistoryCategories.Submission, "Nộp báo cáo giữa kỳ", Utc(11, 30, 1));
        await Event(mine.Id, mine.Students[1], TopicHistoryCategories.Submission, "Nộp đề cương", Utc(11, 30, 2));
        // Hành động của chính GV và hành động không phải nộp bài không tính.
        await Event(mine.Id, w.A, TopicHistoryCategories.Submission, "Nộp báo cáo giữa kỳ", Utc(11, 30, 3));
        await Event(mine.Id, mine.Students[0], TopicHistoryCategories.Group, "Ghi danh", Utc(11, 30, 4));

        var list = (await Send(new ListSupervisedTopicsQuery(w.A, null, null))).Response.Data!;

        var row = Assert.Single(list.Items);
        Assert.Equal(mine.Id, row.TopicId);
        Assert.Equal(2, row.Members.Count);
        Assert.Equal(["Submitted", "Late", "NotSubmitted", "NotOpen"], row.Stages.Select(s => s.State));
        Assert.Equal(["Outline", "Midterm", "Final", "Thesis"], row.Stages.Select(s => s.Kind));
        Assert.Equal(2, row.UnseenCount);
        Assert.Equal(1, row.OpenRequestCount);
        Assert.Equal(["Văn bằng 1"], list.Programs);
        Assert.Single(list.Rounds);
        Assert.Empty((await Send(new ListSupervisedTopicsQuery(w.A, "Thạc sĩ", null))).Response.Data!.Items);

        // Mở side panel: yêu cầu mở và 5 sự kiện mới nhất; GV khác không xem được.
        var detail = (await Send(new GetSupervisionQuery(w.A, mine.Id))).Response.Data!;
        Assert.Equal(["Bổ sung sơ đồ"], detail.OpenRequests.Select(r => r.Content));
        Assert.True(detail.Events.Count <= SupervisionRules.EventLimit);
        Assert.Equal("Ghi danh", detail.Events[0].Action);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new GetSupervisionQuery(w.B, mine.Id))).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new MarkTopicSeenCommand(w.B, mine.Id))).Status);

        // Đã xem → 0, xem lặp không lỗi; SV nộp bản mới sau đó → 1.
        Assert.Equal(TopicResultStatus.Ok, (await Send(new MarkTopicSeenCommand(w.A, mine.Id))).Status);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(TopicResultStatus.Ok, (await Send(new MarkTopicSeenCommand(w.A, mine.Id))).Status);
        Assert.Equal(0, (await Send(new ListSupervisedTopicsQuery(w.A, null, null))).Response.Data!.Items[0].UnseenCount);
        await Event(mine.Id, mine.Students[0], TopicHistoryCategories.Submission, "Nộp báo cáo cuối kỳ", Utc(12, 2, 1));
        Assert.Equal(1, (await Send(new ListSupervisedTopicsQuery(w.A, null, null))).Response.Data!.Items[0].UnseenCount);
        Assert.Equal(1, await Read(db => db.TopicSeenMarkers.CountAsync()));
    }

    [Fact]
    public async Task SeenStaysMonotonicWhenAnOlderClockCallsLater()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await Send(new MarkTopicSeenCommand(w.A, t.Id));
        var first = await Read(db => db.TopicSeenMarkers.Select(m => m.SeenAt).SingleAsync());
        _clock.Advance(TimeSpan.FromHours(-2));
        await Send(new MarkTopicSeenCommand(w.A, t.Id));
        Assert.Equal(first, await Read(db => db.TopicSeenMarkers.Select(m => m.SeenAt).SingleAsync()));
    }
}
