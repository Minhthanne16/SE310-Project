using Backend.Application;
using Backend.Application.Common.Storage;
using Backend.Application.Notifications;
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

// P08-S01: gửi thông báo thủ công theo phạm vi, Bảng thông báo, ẩn "Tôi đã gửi" (PDR-038), tab Thông báo của đề tài
// và thông báo đổi mốc đợt (PDR-067/R49). Handler thật trên EF Core SQLite.
public sealed class NoticeWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    public NoticeWorkflowTests()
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

    private async Task<T> Send<T>(IRequest<T> request)
    {
        _clock.Advance(TimeSpan.FromMinutes(1));
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    // Đợt đang diễn ra: đề tài 1 (2 SV) và 2 (1 SV) của GV A, đề tài 3 (1 SV) của GV B; sinh viên là người tham gia đợt.
    private async Task<(ScoreWorkflowTests.World W, ScoreWorkflowTests.TopicInfo[] T)> Setup()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t1 = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 2));
        var t2 = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1));
        var t3 = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1));
        await Read(async db =>
        {
            var third = await db.ThesisTopics.SingleAsync(t => t.Id == t3.Id);
            third.ReviewerId = w.E;
            third.SupervisorId = w.B;
            db.RoundParticipants.AddRange(new[] { t1, t2, t3 }.SelectMany(t => t.Students)
                .Select(id => new RoundParticipant { RoundId = w.RoundId, UserId = id, Kind = ParticipantKind.Student }));
            return await db.SaveChangesAsync();
        });
        return (w, [t1, t2, t3]);
    }

    private Task<TopicResult<NoticeDto>> Post(Guid actor, bool staff, Guid roundId, string? audience = null, Guid[]? topics = null, Guid? id = null) =>
        Send(new SendNoticeCommand(actor, staff, new SendNoticeDto
        {
            Id = id ?? Guid.NewGuid(), RoundId = roundId, Audience = audience, TopicIds = topics?.ToList(),
            Title = "Lịch nộp báo cáo", Body = "Nộp trước thứ Sáu."
        }));

    private async Task<List<NoticeDto>> Board(Guid viewer, Guid roundId, string? source = null, bool staff = false) =>
        (await Send(new ListNoticesQuery(viewer, staff, roundId, source, null, null))).Response.Data!.Items;

    [Fact]
    public async Task StaffSendsToTheChosenScopeOnceEvenWhenTheSameSendIsRepeated()
    {
        var (w, t) = await Setup();
        var id = Guid.NewGuid();

        var first = await Post(w.Staff, true, w.RoundId, "students", id: id);
        var again = await Post(w.Staff, true, w.RoundId, "students", id: id);

        Assert.Equal(TopicResultStatus.Ok, first.Status);
        Assert.Equal(TopicResultStatus.Ok, again.Status);
        Assert.Equal(4, first.Response.Data!.RecipientCount);
        Assert.Equal("Tất cả sinh viên của đợt", first.Response.Data.Audience);
        var rows = await Read(db => db.Notifications.Where(n => n.BatchId == id).ToListAsync());
        Assert.Equal(4, rows.Count);
        Assert.Equal(t.SelectMany(x => x.Students).OrderBy(x => x), rows.Select(r => r.RecipientUserId).OrderBy(x => x));
        // Mỗi sinh viên gắn với đề tài của nhóm mình để bài hiện ở tab Thông báo của đề tài.
        Assert.All(rows, r => Assert.Equal(t.Single(x => x.Students.Contains(r.RecipientUserId)).Id, r.TopicId));
        Assert.Equal(1, await Read(db => db.NotificationPosts.CountAsync()));

        // Người khác dùng lại mã lần gửi bị từ chối; giảng viên nhận được bài gửi "giảng viên".
        Assert.Equal(TopicResultStatus.Conflict, (await Post(w.A, false, w.RoundId, topics: [t[0].Id], id: id)).Status);
        var lecturers = await Post(w.Staff, true, w.RoundId, "lecturers");
        Assert.Equal(5, lecturers.Response.Data!.RecipientCount);
        Assert.Equal(TopicResultStatus.Invalid, (await Post(w.Staff, true, w.RoundId, "nobody")).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Post(w.Staff, true, Guid.NewGuid(), "all")).Status);
    }

    // PDR-079 (P5): tab Thông báo của trang đợt, Giáo vụ gửi toàn đợt; đợt Nháp/Kết thúc không gửi được;
    // giảng viên ngoài đợt không đọc được thông báo của đợt.
    [Fact]
    public async Task StaffBroadcastReachesEveryStudentAndLecturerOnlyWhileTheRoundRuns()
    {
        var (w, t) = await Setup();

        var all = await Post(w.Staff, true, w.RoundId, "all");

        Assert.Equal(TopicResultStatus.Ok, all.Status);
        Assert.Equal("Tất cả người dùng của đợt", all.Response.Data!.Audience);
        var students = await Post(w.Staff, true, w.RoundId, "students");
        var lecturers = await Post(w.Staff, true, w.RoundId, "lecturers");
        Assert.Equal(students.Response.Data!.RecipientCount + lecturers.Response.Data!.RecipientCount, all.Response.Data.RecipientCount);
        var reached = await Read(db => db.Notifications.Where(n => n.BatchId == all.Response.Data.Id).Select(n => n.RecipientUserId).ToListAsync());
        Assert.Contains(w.A, reached);
        Assert.Contains(w.B, reached);
        Assert.All(t.SelectMany(x => x.Students), s => Assert.Contains(s, reached));

        var outsider = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, $"GVX{Guid.NewGuid():N}"[..12]));
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new ListNoticesQuery(outsider, false, w.RoundId, null, null, null))).Status);
        Assert.Equal(3, (await Board(w.Staff, w.RoundId, "mine", staff: true)).Count);

        await SetStatus(w.RoundId, RoundStatus.Finished);
        Assert.Equal(TopicResultStatus.Conflict, (await Post(w.Staff, true, w.RoundId, "all")).Status);
        await SetStatus(w.RoundId, RoundStatus.Draft);
        Assert.Equal(TopicResultStatus.NotFound, (await Post(w.Staff, true, w.RoundId, "all")).Status);
        Assert.Equal(3, await Read(db => db.NotificationPosts.CountAsync()));
    }

    // PDR-079 (P5, G5): tab Thông báo trang đợt liệt kê mọi bài của đợt cho Giáo vụ; "Tôi đã gửi" vẫn chỉ bài mình chưa ẩn.
    [Fact]
    public async Task StaffSeesEveryNoticeOfTheRoundButHidesOnlyTheirOwn()
    {
        var (w, t) = await Setup();
        var group = await Post(w.A, false, w.RoundId, topics: [t[0].Id]);
        var mine = await Post(w.Staff, true, w.RoundId, "all");
        Assert.Equal(TopicResultStatus.Ok, (await Send(new HideNoticeCommand(w.Staff, mine.Response.Data!.Id))).Status);

        var round = await Board(w.Staff, w.RoundId, staff: true);
        Assert.Equal([mine.Response.Data.Id, group.Response.Data!.Id], round.Select(n => n.Id));
        var fromLecturer = round.Single(n => n.Id == group.Response.Data.Id);
        Assert.False(fromLecturer.Mine);
        Assert.Equal("Từ giảng viên", fromLecturer.Source);
        Assert.Null(fromLecturer.Audience);
        Assert.Empty(await Board(w.Staff, w.RoundId, "mine", staff: true));
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new HideNoticeCommand(w.Staff, group.Response.Data.Id))).Status);
        // Giảng viên khác vẫn chỉ thấy bài mình nhận hoặc gửi.
        Assert.Equal([mine.Response.Data.Id], (await Board(w.B, w.RoundId)).Select(n => n.Id));
    }

    private Task<int> SetStatus(Guid roundId, RoundStatus status) => Read(async db =>
    {
        var round = await db.ThesisRounds.SingleAsync(r => r.Id == roundId);
        round.Status = status;
        return await db.SaveChangesAsync();
    });

    [Fact]
    public async Task LecturerSendsOnlyToGroupsTheySupervise()
    {
        var (w, t) = await Setup();

        var others = await Post(w.A, false, w.RoundId, topics: [t[0].Id, t[2].Id]);
        var empty = await Post(w.A, false, w.RoundId, topics: []);
        var own = await Post(w.A, false, w.RoundId, topics: [t[0].Id]);
        var all = await Post(w.A, false, w.RoundId, topics: [t[0].Id, t[1].Id]);

        Assert.Equal(TopicResultStatus.Forbidden, others.Status);
        Assert.Equal(TopicResultStatus.Invalid, empty.Status);
        Assert.Equal("Nhóm DT-001", own.Response.Data!.Audience);
        Assert.Equal(2, own.Response.Data.RecipientCount);
        Assert.Equal("Tất cả nhóm hướng dẫn", all.Response.Data!.Audience);
        Assert.Equal(0, await Read(db => db.Notifications.CountAsync(n => t[2].Students.Contains(n.RecipientUserId))));
    }

    [Fact]
    public async Task StudentsSeeOnlyNoticesOfTheirOwnGroupAndRound()
    {
        var (w, t) = await Setup();
        await Post(w.A, false, w.RoundId, topics: [t[0].Id]);
        await Post(w.Staff, true, w.RoundId, "students");

        var inGroup = await Board(t[0].Students[1], w.RoundId);
        var outside = await Board(t[1].Students[0], w.RoundId);

        Assert.Equal(["Từ giáo vụ", "Từ giảng viên"], inGroup.Select(n => n.Source));
        Assert.Equal(["Từ giáo vụ"], outside.Select(n => n.Source));
        Assert.Single(await Board(t[0].Students[0], w.RoundId, "giaovu"));
        Assert.All(inGroup, n => { Assert.False(n.Mine); Assert.Null(n.Audience); });
        var topicNotices = (await Send(new ListTopicNoticesQuery(t[0].Students[0], ViewerRole.Student, t[0].Id))).Response.Data!;
        Assert.Equal(2, topicNotices.Count);
        Assert.Single((await Send(new ListTopicNoticesQuery(w.A, ViewerRole.Lecturer, t[1].Id))).Response.Data!);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new ListTopicNoticesQuery(t[1].Students[0], ViewerRole.Student, t[0].Id))).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new ListTopicNoticesQuery(w.B, ViewerRole.Lecturer, t[0].Id))).Status);
        // Sinh viên ngoài đợt không xem được Bảng thông báo của đợt.
        var outsider = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Student, $"SVX{Guid.NewGuid():N}"[..12]));
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new ListNoticesQuery(outsider, false, w.RoundId, null, null, null))).Status);
    }

    [Fact]
    public async Task HidingASentNoticeOnlyAffectsTheSendersList()
    {
        var (w, t) = await Setup();
        var notice = (await Post(w.A, false, w.RoundId, topics: [t[0].Id])).Response.Data!;
        var reader = t[0].Students[0];
        var row = await Read(db => db.Notifications.SingleAsync(n => n.BatchId == notice.Id && n.RecipientUserId == reader));
        await Send(new MarkNotificationsReadCommand(reader, [row.Id]));
        Assert.Single(await Board(w.A, w.RoundId, "mine"));

        // Người nhận hoặc giảng viên khác không ẩn hộ được.
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new HideNoticeCommand(reader, notice.Id))).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new HideNoticeCommand(w.B, notice.Id))).Status);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new HideNoticeCommand(w.A, notice.Id))).Status);
        var hiddenAt = await Read(db => db.NotificationPosts.Where(p => p.Id == notice.Id).Select(p => p.HiddenAt).SingleAsync());
        Assert.Equal(TopicResultStatus.Ok, (await Send(new HideNoticeCommand(w.A, notice.Id))).Status);

        Assert.Empty(await Board(w.A, w.RoundId, "mine"));
        Assert.Empty(await Board(w.A, w.RoundId));
        Assert.Single(await Board(reader, w.RoundId));
        Assert.Equal(hiddenAt, await Read(db => db.NotificationPosts.Where(p => p.Id == notice.Id).Select(p => p.HiddenAt).SingleAsync()));
        Assert.Equal(w.A, await Read(db => db.NotificationPosts.Where(p => p.Id == notice.Id).Select(p => p.HiddenById).SingleAsync()));
        // Không xóa vật lý: dòng người nhận và trạng thái đã đọc giữ nguyên.
        Assert.Equal(2, await Read(db => db.Notifications.CountAsync(n => n.BatchId == notice.Id)));
        Assert.NotNull(await Read(db => db.Notifications.Where(n => n.Id == row.Id).Select(n => n.ReadAt).SingleAsync()));
        Assert.Contains((await Send(new ListMyNotificationsQuery(reader))).Data!, n => n.Text == "Lịch nộp báo cáo");
    }

    [Fact]
    public async Task ChangingAMilestoneOfARunningRoundNotifiesItsAudienceOnce()
    {
        var (w, t) = await Setup();
        await Read(async db =>
        {
            var grading = await db.RoundMilestones.SingleAsync(m => m.RoundId == w.RoundId && m.Key == MilestoneKey.Grading);
            grading.NotifyAudience = NotifyAudience.Lecturers;
            return await db.SaveChangesAsync();
        });
        RoundMilestonesInputDto Input(int extraDays) => new()
        {
            Milestones = Read(db => db.RoundMilestones.AsNoTracking().Where(m => m.RoundId == w.RoundId).ToListAsync()).Result
                .OrderBy(m => m.Key).Select(m => new RoundMilestoneInputDto
                {
                    Key = RoundRules.KeyName(m.Key),
                    StartDate = m.StartDate!.Value.ToString("yyyy-MM-dd"),
                    EndDate = (m.Key == MilestoneKey.Grading ? m.EndDate!.Value.AddDays(extraDays) : m.EndDate!.Value).ToString("yyyy-MM-dd"),
                    NotifyAudience = RoundRules.Label(m.NotifyAudience),
                    AllowLate = m.AllowLate
                }).ToList()
        };

        var changed = await Send(new UpdateRoundMilestonesCommand(w.RoundId, Input(2)));
        var repeated = await Send(new UpdateRoundMilestonesCommand(w.RoundId, Input(0)));

        Assert.Equal(RoundResultStatus.Ok, changed.Status);
        Assert.Equal(RoundResultStatus.Ok, repeated.Status);
        var sent = await Read(db => db.Notifications.Where(n => n.Kind == NotificationKinds.Deadline).ToListAsync());
        // Mốc "Thời gian cho điểm" chỉ báo giảng viên; lưu lại y nguyên không gửi thêm.
        Assert.Equal(5, sent.Count);
        Assert.Equal(new[] { w.A, w.B, w.C, w.D, w.E }.OrderBy(x => x), sent.Select(n => n.RecipientUserId).OrderBy(x => x));
        Assert.All(sent, n => Assert.Contains("đổi mốc", n.Text));
        Assert.DoesNotContain(sent, n => t.SelectMany(x => x.Students).Contains(n.RecipientUserId));
    }

    // Review #56: gia hạn nộp trễ mà giữ nguyên hạn thường vẫn phải báo hạn trễ mới; tắt nộp trễ cũng báo.
    [Fact]
    public async Task ChangingOnlyTheLateDeadlineNotifiesTheNewLateDate()
    {
        var (w, _) = await Setup();
        var final = await Read(db => db.RoundMilestones.AsNoTracking().SingleAsync(m => m.RoundId == w.RoundId && m.Key == MilestoneKey.Final));
        var end = final.EndDate!.Value;
        RoundMilestonesInputDto Input(bool allowLate, DateOnly? lateEnd) => new()
        {
            Milestones = Read(db => db.RoundMilestones.AsNoTracking().Where(m => m.RoundId == w.RoundId).ToListAsync()).Result
                .OrderBy(m => m.Key).Select(m => new RoundMilestoneInputDto
                {
                    Key = RoundRules.KeyName(m.Key),
                    StartDate = m.StartDate!.Value.ToString("yyyy-MM-dd"),
                    EndDate = m.EndDate!.Value.ToString("yyyy-MM-dd"),
                    NotifyAudience = RoundRules.Label(m.NotifyAudience),
                    AllowLate = m.Key == MilestoneKey.Final ? allowLate : m.AllowLate,
                    LateEndDate = m.Key == MilestoneKey.Final ? lateEnd?.ToString("yyyy-MM-dd") : m.LateEndDate?.ToString("yyyy-MM-dd")
                }).ToList()
        };
        async Task<List<string>> Texts() =>
            await Read(db => db.Notifications.Where(n => n.Kind == NotificationKinds.Deadline).OrderBy(n => n.CreatedAt)
                .Select(n => n.Text).Distinct().ToListAsync());

        var opened = await Send(new UpdateRoundMilestonesCommand(w.RoundId, Input(true, end.AddDays(2))));
        Assert.True(opened.Status == RoundResultStatus.Ok, opened.Response.Message);
        var extended = await Send(new UpdateRoundMilestonesCommand(w.RoundId, Input(true, end.AddDays(4))));
        Assert.True(extended.Status == RoundResultStatus.Ok, extended.Response.Message);

        var texts = await Texts();
        Assert.Contains(texts, t => t.Contains($"nộp trễ đến {end.AddDays(2):dd/MM/yyyy}"));
        var latest = Assert.Single(texts, t => t.Contains($"nộp trễ đến {end.AddDays(4):dd/MM/yyyy}"));
        Assert.Contains($"{end:dd/MM/yyyy}, nộp trễ đến", latest);

        Assert.Equal(RoundResultStatus.Ok, (await Send(new UpdateRoundMilestonesCommand(w.RoundId, Input(false, null)))).Status);
        Assert.Contains(await Texts(), t => t.Contains("không còn nhận nộp trễ"));
    }

    // Review #56: "Tôi đã gửi" phân trang để người gửi tìm và ẩn được bài cũ.
    [Fact]
    public async Task SentListPagesWithOffsetSoOldPostsStayReachable()
    {
        var (w, t) = await Setup();
        for (var i = 0; i < 3; i++) Assert.Equal(TopicResultStatus.Ok, (await Post(w.A, false, w.RoundId, topics: [t[0].Id])).Status);

        var first = (await Send(new ListNoticesQuery(w.A, false, w.RoundId, "mine", null, 2))).Response.Data!;
        var rest = (await Send(new ListNoticesQuery(w.A, false, w.RoundId, "mine", null, 2, 2))).Response.Data!;

        Assert.Equal(3, first.Total);
        Assert.Equal(2, first.Items.Count);
        var oldest = Assert.Single(rest.Items);
        Assert.DoesNotContain(first.Items, n => n.Id == oldest.Id);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new HideNoticeCommand(w.A, oldest.Id))).Status);
        Assert.Equal(2, (await Send(new ListNoticesQuery(w.A, false, w.RoundId, "mine", null, 2))).Response.Data!.Total);
    }
}
