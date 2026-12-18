using Backend.Application;
using Backend.Application.Common.Storage;
using Backend.Application.Evaluations;
using Backend.Application.Reviewers;
using Backend.Application.Scores;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// P07-S02/S03: tính điểm/lệch khi lưu phiếu (PDR-065/066/049), xác nhận/hủy/công bố theo nhóm đề tài (PDR-049/005/011),
// chạy handler thật trên repository EF Core thật (SQLite trong bộ nhớ). Nhập phiếu (P07-S01) ở ScoreSheetWorkflowTests.
public sealed class ScoreWorkflowTests : IDisposable
{
    // 01/12/2026 10:00 giờ Việt Nam: đã hết hạn đăng ký, chưa hết hạn chốt bản cuối (20/12).
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 3, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(Now);

    // Đề tài mà kho giả lập ném lỗi ngoài dự kiến khi xử lý kết quả.
    private Guid _broken;

    public ScoreWorkflowTests()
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
        services.AddScoped<IScoreRepository>(sp =>
            new FaultyScores(new ScoreRepository(sp.GetRequiredService<ApplicationDbContext>()), () => _broken));
        services.AddScoped<IReminderRepository, Backend.Infrastructure.Repositories.Notifications.ReminderRepository>();
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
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

    private async Task Db(Func<ApplicationDbContext, Task> action)
    {
        using var scope = _provider.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    // Đợt đang diễn ra: A hướng dẫn, B phản biện, C chủ tịch, D thư ký, E ngoài đề tài; mẫu 2 + 2 + 6 = 10 điểm cho cả ba loại.
    internal sealed class World
    {
        public Guid RoundId, Staff, A, B, C, D, E, TemplateId, CouncilId;
        public Guid[] Leaves = [];
        public int Topics;
    }

    internal sealed record TopicInfo(Guid Id, Guid[] Students);

    private static async Task<Guid> User(ApplicationDbContext db, UserRole role, string name)
    {
        var code = $"{role.ToString()[..2]}{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        return await RoundWorkflowTests.SeedUser(db, role, code, name);
    }

    private async Task<World> NewWorld()
    {
        World w = null!;
        await Db(async db => w = await SeedWorld(db));
        return w;
    }

    internal static async Task<World> SeedWorld(ApplicationDbContext db)
    {
        var w = new World();
        {
            w.Staff = await User(db, UserRole.AcademicAffairs, "Giáo vụ");
            w.A = await User(db, UserRole.Lecturer, "GV Hướng dẫn");
            w.B = await User(db, UserRole.Lecturer, "GV Phản biện");
            w.C = await User(db, UserRole.Lecturer, "GV Chủ tịch");
            w.D = await User(db, UserRole.Lecturer, "GV Thư ký");
            w.E = await User(db, UserRole.Lecturer, "GV Khác");
            var start = new DateOnly(2026, 9, 1);
            var round = new ThesisRound
            {
                Name = $"Đợt {Guid.NewGuid():N}", Program = "Văn bằng 1", PeriodLabel = "K1", Status = RoundStatus.Running,
                TopicsPublishedAt = new DateTime(2026, 9, 5, 0, 0, 0, DateTimeKind.Utc), OpenedAt = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
                Milestones = Enum.GetValues<MilestoneKey>().Select(k => new RoundMilestone
                {
                    Key = k,
                    StartDate = k == MilestoneKey.Finalize ? new DateOnly(2026, 12, 10) : start.AddDays(((int)k - 1) * 10),
                    EndDate = k == MilestoneKey.Finalize ? new DateOnly(2026, 12, 20) : start.AddDays(((int)k - 1) * 10 + 5),
                    AllowLate = ThesisRound.HasLateToggle(k) ? false : null
                }).ToList()
            };
            round.NormalizedName = ThesisRound.NormalizeName(round.Name);
            round.Participants.AddRange(new[] { w.A, w.B, w.C, w.D, w.E }.Select(id => new RoundParticipant { UserId = id, Kind = ParticipantKind.Lecturer }));
            db.ThesisRounds.Add(round);
            var template = new EvaluationTemplate
            {
                Name = $"Mẫu {Guid.NewGuid():N}", MaxScore = 10, Status = EvaluationTemplateStatus.Active, IsVersionLocked = true,
                Criteria =
                [
                    new EvaluationCriterion
                    {
                        Name = "Báo cáo", MaxScore = 4, SortOrder = 0,
                        SubCriteria = [new EvaluationSubCriterion { Name = "Hình thức", MaxScore = 2, SortOrder = 0 },
                            new EvaluationSubCriterion { Name = "Nội dung", MaxScore = 2, SortOrder = 1 }]
                    },
                    new EvaluationCriterion
                    {
                        Name = "Sản phẩm", MaxScore = 6, SortOrder = 1,
                        SubCriteria = [new EvaluationSubCriterion { Name = "Demo", MaxScore = 6, SortOrder = 0 }]
                    }
                ]
            };
            template.NormalizedName = EvaluationTemplate.NormalizeName(template.Name);
            db.EvaluationTemplates.Add(template);
            foreach (var role in Enum.GetValues<GradingRole>())
                db.EvaluationTemplateAssignments.Add(new EvaluationTemplateAssignment { RoundId = round.Id.ToString(), Role = role, TemplateId = template.Id });
            var council = new DefenseCouncil
            {
                RoundId = round.Id, Name = "HĐ 1", ChairId = w.C, SecretaryId = w.D, DefenseDate = new DateOnly(2026, 11, 25),
                Room = "B1", NormalizedRoom = "b1", Status = CouncilStatus.Published, PublishedAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)
            };
            db.DefenseCouncils.Add(council);
            await db.SaveChangesAsync();
            w.RoundId = round.Id;
            w.TemplateId = template.Id;
            w.CouncilId = council.Id;
            var criteria = template.Criteria.OrderBy(c => c.SortOrder).ToList();
            w.Leaves = [.. criteria.SelectMany(c => c.SubCriteria.OrderBy(s => s.SortOrder)).Select(s => s.Id)];
        }
        return w;
    }

    // Đề tài Đang thực hiện có nhóm students SV, GVPB B, lượt bảo vệ trong hội đồng; finalReport = đã nộp báo cáo cuối kỳ.
    private async Task<TopicInfo> NewTopic(World w, int students, bool finalReport = true)
    {
        TopicInfo info = null!;
        await Db(async db => info = await SeedTopic(db, w, students, finalReport));
        return info;
    }

    internal static async Task<TopicInfo> SeedTopic(ApplicationDbContext db, World w, int students, bool finalReport = true,
        bool seedSlot = true)
    {
        {
            var ids = new List<Guid>();
            for (var i = 0; i < students; i++) ids.Add(await User(db, UserRole.Student, $"Sinh viên {(char)('A' + i)}"));
            var group = new ThesisGroup { RoundId = w.RoundId, RepresentativeId = ids[0] };
            group.Members.AddRange(ids.Select(id => new GroupMember { RoundId = w.RoundId, StudentId = id }));
            db.ThesisGroups.Add(group);
            var topic = new ThesisTopic
            {
                RoundId = w.RoundId, Number = ++w.Topics, Title = $"Đề tài {w.Topics}", Description = "Mô tả", Field = "CNPM",
                SupervisorId = w.A, ReviewerId = w.B, Status = TopicStatus.InProgress, GroupId = group.Id,
                OutlineApprovedAt = new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc)
            };
            db.ThesisTopics.Add(topic);
            if (seedSlot)
                db.DefenseSlots.Add(new DefenseSlot { CouncilId = w.CouncilId, TopicId = topic.Id, Order = w.Topics,
                    StartTime = new TimeOnly(7 + w.Topics, 0), EndTime = new TimeOnly(7 + w.Topics, 45) });
            await db.SaveChangesAsync();
            if (finalReport) await AddSubmission(db, topic.Id, SubmissionKind.Final, ids[0]);
            return new TopicInfo(topic.Id, [.. ids]);
        }
    }

    internal static async Task<Guid> AddSubmission(ApplicationDbContext db, Guid topicId, SubmissionKind kind, Guid by)
    {
        var no = await db.TopicSubmissions.CountAsync(s => s.TopicId == topicId && s.Kind == kind) + 1;
        var row = new TopicSubmission { TopicId = topicId, Kind = kind, VersionNo = no, ObjectKey = $"k/{Guid.NewGuid()}", FileName = "bai.pdf", SubmittedById = by };
        db.TopicSubmissions.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    // Chia tổng điểm phiếu vào ba tiêu chí cấp cuối (tối đa 2, 2, 6).
    internal static List<ScoreItemInputDto> Items(World w, decimal total)
    {
        var maxes = new[] { 2m, 2m, 6m };
        var left = total;
        return w.Leaves.Select((id, i) =>
        {
            var v = Math.Min(maxes[i], left);
            left -= v;
            return new ScoreItemInputDto { ItemId = id, Score = v };
        }).ToList();
    }

    private static readonly Dictionary<string, ScoreRole> RoleOf = new()
        { ["CBHD"] = ScoreRole.Supervisor, ["CBPB"] = ScoreRole.Reviewer, ["CTHĐ"] = ScoreRole.Chair, ["TKHĐ"] = ScoreRole.Secretary };

    // Lưu phiếu qua API P07-S01, dùng phiên bản hiện có khi sửa.
    internal async Task<TopicResult<ScoreBoardDto>> Save(World w, Guid actor, TopicInfo t, int student, string role, decimal total)
    {
        var r = RoleOf[role];
        var version = await Read(db => db.ScoreSheets.Where(s => s.TopicId == t.Id && s.StudentId == t.Students[student] && s.Role == r)
            .Select(s => (int?)s.Version).FirstOrDefaultAsync());
        return await Send(new SaveScoreSheetCommand(actor, t.Id, t.Students[student], r.ToString(),
            new ScoreSheetInputDto { Version = version, Items = Items(w, total) }));
    }

    private async Task<TopicResultDto> Result(Guid topicId, Guid viewer, ViewerRole role = ViewerRole.AcademicAffairs) =>
        (await Send(new GetTopicResultQuery(topicId, viewer, role))).Response.Data!;

    private async Task Ok(World w, Guid actor, TopicInfo t, int student, string role, decimal total)
    {
        var result = await Save(w, actor, t, student, role, total);
        Assert.True(result.Status == TopicResultStatus.Ok, result.Response.Message);
    }

    // Đủ bốn phiếu không lệch cho mọi sinh viên: HD/PB trước, hội đồng sau (luồng PDR-066 mục 2).
    private async Task GradeAll(World w, TopicInfo t, decimal score = 8)
    {
        for (var i = 0; i < t.Students.Length; i++)
        {
            await Ok(w, w.A, t, i, "CBHD", score);
            await Ok(w, w.B, t, i, "CBPB", score);
            await Ok(w, w.D, t, i, "CTHĐ", score);
            await Ok(w, w.D, t, i, "TKHĐ", score);
        }
    }

    private Task<ThesisTopic> Topic(Guid id) => Read(db => db.ThesisTopics.AsNoTracking().SingleAsync(t => t.Id == id));
    private Task<List<TopicHistoryEntry>> History(Guid id) =>
        Read(db => db.TopicHistoryEntries.AsNoTracking().Where(h => h.TopicId == id).OrderBy(h => h.CreatedAt).ToListAsync());

    private async Task<IReadOnlyList<ResultOutcomeDto>> Confirm(World w, params Guid[] ids) =>
        (await Send(new ConfirmResultsCommand(w.Staff, ids))).Response.Data!;
    private async Task<IReadOnlyList<ResultOutcomeDto>> Publish(World w, params Guid[] ids) =>
        (await Send(new PublishResultsCommand(w.Staff, ids))).Response.Data!;

    [Fact]
    public async Task TwoStudentsGetIndependentScoresAndTopicMovesThroughGradingStates()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 2);

        await Ok(w, w.A, t, 0, "CBHD", 8);
        Assert.Equal(TopicStatus.Grading, (await Topic(t.Id)).Status);
        await Ok(w, w.B, t, 0, "CBPB", 8.5m);
        await Ok(w, w.D, t, 0, "CTHĐ", 8);
        await Ok(w, w.D, t, 0, "TKHĐ", 9);
        // Sinh viên thứ hai chưa đủ phiếu: cả đề tài vẫn Đang cho điểm.
        Assert.Equal(TopicStatus.Grading, (await Topic(t.Id)).Status);
        await Ok(w, w.A, t, 1, "CBHD", 6);
        await Ok(w, w.B, t, 1, "CBPB", 6.5m);
        await Ok(w, w.D, t, 1, "CTHĐ", 6);
        var last = await Save(w, w.D, t, 1, "TKHĐ", 7);

        Assert.Equal(TopicResultStatus.Ok, last.Status);
        Assert.Equal(TopicStatus.Graded, (await Topic(t.Id)).Status);
        var view = await Result(t.Id, w.Staff);
        // (8 + 9 + 2×8 + 2×8,5) / 6 = 8,333… → 8,3 Giỏi; (6 + 7 + 12 + 13) / 6 = 6,333… → 6,3 Trung bình.
        Assert.Equal(8.3m, view.Students[0].Total);
        Assert.Equal("Giỏi", view.Students[0].Grade);
        Assert.Equal(6.3m, view.Students[1].Total);
        Assert.Equal("Trung bình", view.Students[1].Grade);
        Assert.Equal(9m, view.Students[0].Scores["TKHĐ"]);
        var history = await History(t.Id);
        Assert.Equal(8, history.Count(h => h.Category == TopicHistoryCategories.Score && h.Action.StartsWith("Nhập điểm")));
        Assert.Contains(history, h => h.Detail!.Contains("Đang thực hiện → Đang cho điểm"));
        Assert.Contains(history, h => h.Detail!.Contains("Đang cho điểm → Đã cho điểm"));
    }

    [Fact]
    public async Task OwnDeviatingScoreIsBlockedAtThresholdAndOthersAreFlaggedAndNotified()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        await Ok(w, w.A, t, 0, "CBHD", 8);
        await Ok(w, w.B, t, 0, "CBPB", 8);
        await Ok(w, w.D, t, 0, "TKHĐ", 8);

        // Điểm KL = (c + 40) / 6; c = 5,5 lệch 2,08 → chặn; c = 6 lệch 1,67 → lưu (điểm thành phần lẻ đến 0,5).
        var atThreshold = await Save(w, w.D, t, 0, "CTHĐ", 5.5m);
        Assert.Equal(TopicResultStatus.Conflict, atThreshold.Status);
        Assert.Contains("lệch 2", atThreshold.Response.Message);
        Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.D, t, 0, "CTHĐ", 6m)).Status);
        Assert.Equal(TopicStatus.Graded, (await Topic(t.Id)).Status);

        // GVHD hạ điểm làm lộ điểm CTHĐ của hội đồng lệch: phiếu GVHD vẫn lưu, gắn cờ, báo cả Chủ tịch và Thư ký.
        var lower = await Save(w, w.A, t, 0, "CBHD", 6.5m);
        Assert.Equal(TopicResultStatus.Ok, lower.Status);
        Assert.Equal(TopicStatus.Graded, (await Topic(t.Id)).Status);
        // KL = (6 + 8 + 13 + 19) / 6 = 7,667: CTHĐ cách 1,67 → chưa lệch.
        Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.B, t, 0, "CBPB", 9.5m)).Status);
        var flagged = await Save(w, w.A, t, 0, "CBHD", 9.5m);
        // KL = (6 + 8 + 19 + 19) / 6 = 8,667: CTHĐ cách 2,67 → lệch.
        Assert.Equal(TopicResultStatus.Ok, flagged.Status);
        Assert.Equal(TopicStatus.Deviation, (await Topic(t.Id)).Status);
        Assert.Equal(["Chair"], flagged.Response.Data!.Students.Single().DeviatedRoles);
        Assert.Equal(["CTHĐ"], (await Result(t.Id, w.Staff)).Students[0].Deviations.Select(d => d.Role));
        var notified = await Read(db => db.Notifications.Where(n => n.Text.Contains("lệch")).Select(n => n.RecipientUserId).ToListAsync());
        Assert.Equal(new[] { w.C, w.D }.OrderBy(x => x), notified.OrderBy(x => x));
        Assert.Contains(await History(t.Id), h => h.Action == "Gắn cờ lệch điểm");

        // Có lệch thì Chủ tịch được sửa phiếu hội đồng; hết lệch thì về Đã cho điểm.
        Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.C, t, 0, "CTHĐ", 8)).Status);
        Assert.Equal(TopicStatus.Graded, (await Topic(t.Id)).Status);
        Assert.Contains(await History(t.Id), h => h.Action == "Sửa điểm CTHĐ" && h.ActorUserId == w.C);
    }

    // QĐ 159 Đ13 (PDR-087): CBPB dưới 5 chỉ báo Giáo vụ, không chặn và không báo lại khi sửa tiếp dưới 5.
    [Fact]
    public async Task ReviewerScoreBelowFiveNotifiesStaffOnceWithoutBlocking()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        Task<int> Warnings() => Read(db => db.Notifications.CountAsync(n => n.RecipientUserId == w.Staff && n.Text.Contains("dưới 5")));

        await Ok(w, w.B, t, 0, "CBPB", 6);
        Assert.Equal(0, await Warnings());
        await Ok(w, w.B, t, 0, "CBPB", 4.5m);
        Assert.Equal(1, await Warnings());
        await Ok(w, w.B, t, 0, "CBPB", 4);
        Assert.Equal(1, await Warnings());
    }

    [Fact]
    public async Task DeviationUsesRoundWeightsAndThreshold()
    {
        var w = await NewWorld();
        await Db(async db =>
        {
            var round = await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId);
            round.GradingConfig.WeightSupervisor = 1;
            round.GradingConfig.WeightReviewer = 1;
            round.GradingConfig.DeviationThreshold = 1.5m;
            await db.SaveChangesAsync();
        });
        var t = await NewTopic(w, 1);
        await Ok(w, w.A, t, 0, "CBHD", 8);
        await Ok(w, w.B, t, 0, "CBPB", 8);
        await Ok(w, w.D, t, 0, "TKHĐ", 8);

        // Hệ số 1:1:1:1, ngưỡng 1,5: CT 6 → KL 7,5, lệch đúng 1,5 → chặn; CT 6,5 → lệch 1,125 → lưu, KL 7,6.
        Assert.Equal(TopicResultStatus.Conflict, (await Save(w, w.D, t, 0, "CTHĐ", 6)).Status);
        var saved = await Save(w, w.D, t, 0, "CTHĐ", 6.5m);
        Assert.Equal(TopicResultStatus.Ok, saved.Status);
        var result = await Result(t.Id, w.Staff);
        Assert.Equal(7.6m, result.Students[0].Total);
        Assert.Equal(1.5m, result.Config.DeviationThreshold);
    }

    [Fact]
    public async Task ConfirmIsPerWholeTopicAndBatchReportsSkippedTopics()
    {
        var w = await NewWorld();
        var graded = await NewTopic(w, 2);
        var partial = await NewTopic(w, 2);
        var untouched = await NewTopic(w, 1);
        await GradeAll(w, graded);
        // Một sinh viên đủ, sinh viên kia thiếu CTHĐ/TKHĐ: chặn cả đề tài.
        await Ok(w, w.A, partial, 0, "CBHD", 8);
        await Ok(w, w.B, partial, 0, "CBPB", 8);
        await Ok(w, w.D, partial, 0, "CTHĐ", 8);
        await Ok(w, w.D, partial, 0, "TKHĐ", 8);
        await Ok(w, w.A, partial, 1, "CBHD", 8);
        await Ok(w, w.B, partial, 1, "CBPB", 8);

        var result = await Send(new ConfirmResultsCommand(w.Staff, [graded.Id, partial.Id, untouched.Id, Guid.NewGuid()]));

        var outcomes = result.Response.Data!;
        Assert.Contains("bị bỏ qua", result.Response.Message);
        Assert.True(outcomes[0].Ok);
        Assert.False(outcomes[1].Ok);
        Assert.Equal("Chưa đủ điểm. Thiếu CTHĐ, TKHĐ của Sinh viên B.", outcomes[1].Message);
        Assert.Equal("Chưa có điểm.", outcomes[2].Message);
        Assert.Equal(TopicRules.NotFoundMessage, outcomes[3].Message);
        Assert.Equal(TopicStatus.Confirmed, (await Topic(graded.Id)).Status);
        Assert.Equal(TopicStatus.Grading, (await Topic(partial.Id)).Status);
        // Lặp lại không ghi thêm lịch sử.
        Assert.Equal("Đã xác nhận rồi.", (await Confirm(w, graded.Id)).Single().Message);
        Assert.Single(await History(graded.Id), h => h.Action == "Xác nhận kết quả");
        // Đã xác nhận thì khóa sửa điểm cả nhóm.
        var edit = await Save(w, w.A, graded, 1, "CBHD", 7);
        Assert.Equal(TopicResultStatus.Conflict, edit.Status);
        Assert.Equal(ScoreSheetPolicy.ConfirmedMessage, edit.Response.Message);
        Assert.StartsWith("Chưa đủ điểm.", (await Result(partial.Id, w.Staff)).ConfirmBlocker);
    }

    [Fact]
    public async Task DeviationBlocksConfirmAndReminderGoesOnlyToDeviatingGraders()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        await Ok(w, w.D, t, 0, "CTHĐ", 5);
        await Ok(w, w.D, t, 0, "TKHĐ", 7);
        await Ok(w, w.B, t, 0, "CBPB", 8);
        await Ok(w, w.A, t, 0, "CBHD", 8);
        Assert.Equal(TopicStatus.Deviation, (await Topic(t.Id)).Status);

        Assert.StartsWith("Còn điểm lệch", (await Confirm(w, t.Id)).Single().Message);
        var remind = (await Send(new RemindDeviationsCommand(w.Staff, [t.Id], "Xem lại phiếu hội đồng"))).Response.Data!.Single();

        Assert.True(remind.Ok);
        var sent = await Read(db => db.Notifications.Where(n => n.Text == "Xem lại phiếu hội đồng").ToListAsync());
        Assert.Equal(new[] { w.C, w.D }.OrderBy(x => x), sent.Select(n => n.RecipientUserId).OrderBy(x => x));
        Assert.Contains(await History(t.Id), h => h.Action == "Nhắc lệch điểm");
        Assert.False((await Send(new RemindDeviationsCommand(w.Staff, [(await NewTopic(w, 1)).Id], null))).Response.Data!.Single().Ok);
    }

    [Fact]
    public async Task DeviationReminderReachesEachGraderOncePerTopicPerVietnamDay()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        await Ok(w, w.D, t, 0, "CTHĐ", 5);
        await Ok(w, w.D, t, 0, "TKHĐ", 7);
        await Ok(w, w.B, t, 0, "CBPB", 8);
        await Ok(w, w.A, t, 0, "CBHD", 8);
        Task<int> Notices() => Read(db => db.Notifications.CountAsync(n => n.Text.StartsWith("Giáo vụ nhắc")));
        Task<ResultOutcomeDto> Remind() => Send(new RemindDeviationsCommand(w.Staff, [t.Id], null)).ContinueWith(r => r.Result.Response.Data!.Single());

        Assert.True((await Remind()).Ok);
        Assert.Equal(2, await Notices());
        var again = await Remind();
        Assert.False(again.Ok);
        Assert.StartsWith("Đã nhắc hôm nay", again.Message);
        Assert.Equal(2, await Notices());
        Assert.Equal(1, (await History(t.Id)).Count(h => h.Action == "Nhắc lệch điểm"));

        // Sang ngày Việt Nam kế tiếp thì nhắc lại được.
        _clock.Set(new DateTimeOffset(2026, 12, 2, 3, 0, 0, TimeSpan.Zero));
        Assert.True((await Remind()).Ok);
        Assert.Equal(4, await Notices());
    }

    [Fact]
    public async Task UnexpectedErrorOnOneTopicIsReportedWithoutFailingTheBatch()
    {
        var w = await NewWorld();
        var broken = await NewTopic(w, 1);
        var fine = await NewTopic(w, 1);
        await GradeAll(w, broken);
        await GradeAll(w, fine);
        _broken = broken.Id;

        var outcomes = await Confirm(w, broken.Id, fine.Id);

        Assert.Equal(new[] { false, true }, outcomes.Select(o => o.Ok));
        Assert.Contains("lỗi ngoài dự kiến", outcomes[0].Message);
        Assert.Equal(TopicStatus.Graded, (await Topic(broken.Id)).Status);
        Assert.Equal(TopicStatus.Confirmed, (await Topic(fine.Id)).Status);
    }

    // Giả lập lỗi hạ tầng ở một đề tài; các thao tác khác chạy như thật.
    private sealed class FaultyScores(IScoreRepository inner, Func<Guid> broken) : IScoreRepository
    {
        public Task<IReadOnlyList<ScoreSheet>> ListByTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default) =>
            inner.ListByTopicsAsync(topicIds, cancellationToken);
        public Task<T> WithTopicLockAsync<T>(Guid topicId, Func<Task<T>> action, CancellationToken cancellationToken = default) =>
            inner.WithTopicLockAsync(topicId, () => topicId == broken() ? throw new InvalidOperationException("Lỗi giả lập.") : action(), cancellationToken);
        public Task<bool> TransitionAsync(Guid topicId, TopicStatus from, TopicStatus to, Guid actorId, DateTime now,
            TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default) =>
            inner.TransitionAsync(topicId, from, to, actorId, now, history, notifications, cancellationToken);
        public Task AddNoticesAsync(TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications,
            IReadOnlyCollection<ReminderDispatch>? dispatches = null, CancellationToken cancellationToken = default) =>
            inner.AddNoticesAsync(history, notifications, dispatches, cancellationToken);
    }

    [Fact]
    public async Task UnconfirmBeforePublishNeedsReasonKeepsTraceAndPublishNeedsThesis()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 2);
        await GradeAll(w, t);
        Assert.True((await Confirm(w, t.Id)).Single().Ok);

        Assert.Equal(TopicResultStatus.Invalid, (await Send(new UnconfirmResultCommand(w.Staff, t.Id, "  "))).Status);
        var reopened = await Send(new UnconfirmResultCommand(w.Staff, t.Id, "Thư ký nhập nhầm"));
        Assert.Equal(TopicResultStatus.Ok, reopened.Status);
        var topic = await Topic(t.Id);
        Assert.Equal(TopicStatus.Graded, topic.Status);
        Assert.Null(topic.ResultConfirmedAt);
        await Ok(w, w.D, t, 1, "TKHĐ", 7.5m);
        Assert.True((await Confirm(w, t.Id)).Single().Ok);
        var history = await History(t.Id);
        Assert.Equal(2, history.Count(h => h.Action == "Xác nhận kết quả"));
        Assert.Contains(history, h => h.Action == "Hủy xác nhận kết quả" && h.Detail!.Contains("Thư ký nhập nhầm"));
        Assert.Contains(history, h => h.Action == "Sửa điểm TKHĐ" && h.Detail!.Contains("8 → 7.5"));
        Assert.Equal(8, await Read(db => db.ScoreSheets.CountAsync(s => s.TopicId == t.Id)));

        // Chưa có bản khóa luận: không công bố (PDR-011); có bản nhưng chưa chốt và chưa hết hạn chốt: không công bố.
        Assert.StartsWith("Nhóm chưa nộp bản khóa luận", (await Publish(w, t.Id)).Single().Message);
        Guid thesis = default;
        await Db(async db => thesis = await AddSubmission(db, t.Id, SubmissionKind.Thesis, t.Students[0]));
        Assert.Equal("Nhóm chưa chốt bản khóa luận cuối và chưa hết hạn chốt.", (await Publish(w, t.Id)).Single().Message);
        await Db(async db =>
        {
            var row = await db.ThesisTopics.SingleAsync(x => x.Id == t.Id);
            row.FinalThesisSubmissionId = thesis;
            await db.SaveChangesAsync();
        });
        Assert.True((await Publish(w, t.Id)).Single().Ok);
        Assert.Equal(TopicStatus.Completed, (await Topic(t.Id)).Status);
        Assert.Equal(2, await Read(db => db.Notifications.CountAsync(n => n.Text.Contains("Đã công bố kết quả") && t.Students.Contains(n.RecipientUserId))));
        Assert.Equal("Đã công bố.", (await Publish(w, t.Id)).Single().Message);
        var late = await Send(new UnconfirmResultCommand(w.Staff, t.Id, "Sửa sau công bố"));
        Assert.Equal(TopicResultStatus.Conflict, late.Status);
        Assert.Contains("PDR-005", late.Response.Message);
        Assert.Equal(TopicResultStatus.Conflict, (await Save(w, w.A, t, 0, "CBHD", 7)).Status);
    }

    [Fact]
    public async Task PublishAfterFinalizeDeadlineNeedsAnyThesisAndOnlyConfirmedTopics()
    {
        var w = await NewWorld();
        var withThesis = await NewTopic(w, 1);
        var notConfirmed = await NewTopic(w, 1);
        await GradeAll(w, withThesis);
        await GradeAll(w, notConfirmed);
        Assert.True((await Confirm(w, withThesis.Id)).Single().Ok);
        await Db(db => AddSubmission(db, withThesis.Id, SubmissionKind.Thesis, withThesis.Students[0]));
        _clock.Set(new DateTimeOffset(2026, 12, 21, 3, 0, 0, TimeSpan.Zero));

        var outcomes = await Publish(w, withThesis.Id, notConfirmed.Id);

        Assert.True(outcomes[0].Ok);
        Assert.Equal("Chưa xác nhận kết quả. Xác nhận trước rồi mới công bố.", outcomes[1].Message);
        Assert.Equal(TopicStatus.Graded, (await Topic(notConfirmed.Id)).Status);
    }

    [Fact]
    public async Task StudentsSeeOnlyTheirOwnScoresAndOnlyAfterPublish()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 2);
        var other = await NewTopic(w, 1);
        await GradeAll(w, t);

        var early = await Send(new GetTopicResultQuery(t.Id, t.Students[0], ViewerRole.Student));
        Assert.Equal(TopicResultStatus.Ok, early.Status);
        Assert.Empty(early.Response.Data!.Students);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new GetTopicResultQuery(t.Id, other.Students[0], ViewerRole.Student))).Status);

        Assert.True((await Confirm(w, t.Id)).Single().Ok);
        await Db(async db =>
        {
            var id = await AddSubmission(db, t.Id, SubmissionKind.Thesis, t.Students[0]);
            (await db.ThesisTopics.SingleAsync(x => x.Id == t.Id)).FinalThesisSubmissionId = id;
            await db.SaveChangesAsync();
        });
        Assert.True((await Publish(w, t.Id)).Single().Ok);

        var mine = (await Send(new GetTopicResultQuery(t.Id, t.Students[1], ViewerRole.Student))).Response.Data!;
        Assert.Equal(t.Students[1], mine.Students.Single().StudentId);
        Assert.Equal(8m, mine.Students.Single().Total);
        Assert.All(mine.Students.Single().Scores.Values, v => Assert.Equal(8m, v));
        Assert.Null(mine.ConfirmBlocker);
    }

    [Fact]
    public async Task StudentsNeverSeeScoreHistoryOfTheirOwnProposal()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        await GradeAll(w, t);
        await Db(async db =>
        {
            (await db.ThesisTopics.SingleAsync()).Source = TopicSource.StudentProposal;
            db.Add(new RoundParticipant { RoundId = w.RoundId, UserId = t.Students[0], Kind = ParticipantKind.Student });
            await db.SaveChangesAsync();
        });
        Assert.True((await Confirm(w, t.Id)).Single().Ok);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new UnconfirmResultCommand(w.Staff, t.Id, "CBPB nhập 8 chưa đúng"))).Status);
        Assert.True((await Confirm(w, t.Id)).Single().Ok);

        var asStudent = await Send(new GetTopicQuery(t.Id, t.Students[0], ViewerRole.Student));
        Assert.True(asStudent.Status == TopicResultStatus.Ok, asStudent.Response.Message);
        var mine = await Send(new ListMyProposalsQuery(t.Students[0], w.RoundId));
        Assert.True(mine.Status == TopicResultStatus.Ok, mine.Response.Message);
        // Mục loại Điểm mang điểm số, lý do hủy xác nhận, cờ lệch: sinh viên không thấy ở bất kỳ nơi nào.
        foreach (var history in new[] { asStudent.Response.Data!.History, Assert.Single(mine.Response.Data!.Items).History })
            Assert.DoesNotContain(history, h => h.Category == TopicHistoryCategories.Score
                || (h.Detail ?? "").Contains("CBPB") || h.Action.Contains("ác nhận"));

        var staff = (await Send(new GetTopicQuery(t.Id, w.Staff, ViewerRole.AcademicAffairs))).Response.Data!;
        Assert.Contains(staff.History, h => h.Action == "Xác nhận kết quả");
    }

    [Fact]
    public async Task ResultGradeFollowsTheGradeBoundsOfTheRound()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        await GradeAll(w, t);
        Assert.Equal("Giỏi", (await Result(t.Id, w.Staff)).Students.Single().Grade);

        await Db(async db =>
        {
            var round = await db.ThesisRounds.SingleAsync();
            round.GradingConfig.ExcellentMin = 9.5m;
            round.GradingConfig.GoodMin = 8.5m;
            await db.SaveChangesAsync();
        });

        var view = await Result(t.Id, w.Staff);
        Assert.Equal(8m, view.Students.Single().Total);
        Assert.Equal("Khá", view.Students.Single().Grade);
        Assert.Equal("Khá", (await Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!.Items.Single().Scores!.Single().Grade);
    }

    [Fact]
    public async Task IneligibleTopicIsNeitherGradedConfirmedNorPublished()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 1);
        await GradeAll(w, t);
        Assert.True((await Confirm(w, t.Id)).Single().Ok);
        // PDR-011: Giáo vụ kết thúc Không đủ điều kiện công bố từ Đã xác nhận, giữ phiếu và xác nhận cũ.
        await Db(async db =>
        {
            var row = await db.ThesisTopics.SingleAsync(x => x.Id == t.Id);
            row.Status = TopicStatus.Ineligible;
            row.IneligibleReason = "Không nộp bản khóa luận";
            await db.SaveChangesAsync();
        });

        Assert.Equal("Đề tài đã kết thúc Không đủ điều kiện công bố.", (await Publish(w, t.Id)).Single().Message);
        Assert.Equal("Đề tài đã kết thúc Không đủ điều kiện công bố.", (await Confirm(w, t.Id)).Single().Message);
        Assert.Equal(ScoreSheetPolicy.IneligibleMessage, (await Save(w, w.A, t, 0, "CBHD", 7)).Response.Message);
        Assert.Empty((await Send(new GetTopicResultQuery(t.Id, t.Students[0], ViewerRole.Student))).Response.Data!.Students);
        Assert.Equal(4, await Read(db => db.ScoreSheets.CountAsync(s => s.TopicId == t.Id)));
        Assert.Equal(TopicStatus.Ineligible, (await Topic(t.Id)).Status);
    }

    [Fact]
    public async Task RoundTopicListCarriesScoreRowsForAcademicAffairs()
    {
        var w = await NewWorld();
        var t = await NewTopic(w, 2);
        await Ok(w, w.A, t, 0, "CBHD", 8);

        var item = (await Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!.Items.Single();

        Assert.Equal("Đang cho điểm", item.Status);
        Assert.Equal(2, item.Scores!.Count);
        Assert.Equal(8m, item.Scores[0].Scores["CBHD"]);
        Assert.Null(item.Scores[0].Scores["CTHĐ"]);
        Assert.Null(item.Scores[0].Total);
    }

    // P08-S02 / PDR-078: bảng điểm và phân bố chỉ lấy đề tài Đã xác nhận/Đã hoàn tất, mỗi SV một dòng, khớp điểm kết quả.
    [Fact]
    public async Task GradebookAndDistributionCoverOnlyConfirmedOrPublishedTopics()
    {
        var w = await NewWorld();
        var pair = await NewTopic(w, 2);
        var published = await NewTopic(w, 1);
        var gradedOnly = await NewTopic(w, 1);
        var empty = await NewTopic(w, 1);
        foreach (var role in new[] { "CBHD", "CBPB", "CTHĐ", "TKHĐ" })
        {
            var actor = role switch { "CBHD" => w.A, "CBPB" => w.B, _ => w.D };
            await Ok(w, actor, pair, 0, role, 9);
            await Ok(w, actor, pair, 1, role, 6);
        }
        await GradeAll(w, published, 8);
        await GradeAll(w, gradedOnly, 7);
        Assert.True((await Confirm(w, pair.Id, published.Id)).All(o => o.Ok));
        await Db(async db =>
        {
            var thesis = await AddSubmission(db, published.Id, SubmissionKind.Thesis, published.Students[0]);
            var row = await db.ThesisTopics.SingleAsync(x => x.Id == published.Id);
            row.FinalThesisSubmissionId = thesis;
            row.Title = "=HYPERLINK(\"http://x\")";
            await db.SaveChangesAsync();
        });
        Assert.True((await Publish(w, published.Id)).Single().Ok);

        var stats = (await Send(new Backend.Application.Statistics.GetRoundStatisticsQuery(w.RoundId))).Response.Data!;
        var grades = stats.Grades;

        Assert.Equal(3, grades.Count);
        Assert.DoesNotContain(grades, g => g.TopicId == gradedOnly.Id || g.TopicId == empty.Id);
        var pairRows = grades.Where(g => g.TopicId == pair.Id).ToList();
        Assert.Equal([9m, 6m], pairRows.Select(g => g.Total!.Value).ToArray());
        Assert.All(pairRows, g => Assert.Equal("Đã xác nhận", g.Status));
        Assert.All(pairRows, g => Assert.NotNull(g.ConfirmedAt));
        Assert.All(pairRows, g => Assert.Null(g.PublishedAt));
        var publishedRow = Assert.Single(grades, g => g.TopicId == published.Id);
        Assert.Equal("Đã hoàn tất", publishedRow.Status);
        Assert.NotNull(publishedRow.PublishedAt);
        Assert.Equal(8m, publishedRow.Chair);
        Assert.Equal(8m, publishedRow.ReviewerScore);
        Assert.Equal("GV Phản biện", publishedRow.Reviewer);

        // Cùng điểm với màn kết quả của từng đề tài.
        foreach (var topic in new[] { pair, published })
        {
            var result = await Result(topic.Id, w.Staff);
            foreach (var student in result.Students)
            {
                var row = Assert.Single(grades, g => g.StudentId == student.StudentId);
                Assert.Equal(student.Total, row.Total);
                Assert.Equal(student.Grade, row.Grade);
            }
        }

        var cfg = new RoundGradingConfig();
        var distribution = stats.GradeDistribution;
        Assert.Equal(2, distribution.Topics);
        Assert.Equal(3, distribution.Students);
        Assert.Equal(distribution.Students, distribution.Buckets.Sum(b => b.Count));
        Assert.Equal(7.67m, distribution.Average);
        Assert.Equal(9m, distribution.Highest);
        Assert.Equal(6m, distribution.Lowest);
        foreach (var total in new[] { 9m, 6m, 8m })
            Assert.True(distribution.Buckets.Single(b => b.Grade == ThesisGrade.Classify(total, cfg)).Count > 0);

        // Ô công thức được chặn khi xuất (Xuất hồ sơ đợt, ExcelCell.Safe; RoundExportTests).
        Assert.Equal("'=HYPERLINK(\"http://x\")", Backend.Application.Common.Export.ExcelCell.Safe("=HYPERLINK(\"http://x\")"));
    }

    [Fact]
    public async Task EmptyRoundHasNoGradesAndZeroDistribution()
    {
        var w = await NewWorld();
        var stats = (await Send(new Backend.Application.Statistics.GetRoundStatisticsQuery(w.RoundId))).Response.Data!;
        Assert.Empty(stats.Grades);
        Assert.Equal(0, stats.GradeDistribution.Students);
        Assert.Null(stats.GradeDistribution.Average);
        Assert.Equal(5, stats.GradeDistribution.Buckets.Count);
        Assert.All(stats.GradeDistribution.Buckets, b => Assert.Equal(0, b.Count));
    }

    [Theory]
    [InlineData(7.15, 7.15, 7.15, 7.15, 7.2)]
    [InlineData(7.149, 7.149, 7.149, 7.149, 7.1)]
    [InlineData(10, 10, 10, 10, 10)]
    [InlineData(0, 0, 0, 0, 0)]
    public void FinalScoreRoundsHalfUpToOneDecimal(decimal ct, decimal tk, decimal hd, decimal pb, decimal expected)
    {
        var scores = new Dictionary<ScoreRole, decimal>
            { [ScoreRole.Chair] = ct, [ScoreRole.Secretary] = tk, [ScoreRole.Supervisor] = hd, [ScoreRole.Reviewer] = pb };
        Assert.Equal(expected, ResultRules.Final(scores, new RoundGradingConfig()));
        scores.Remove(ScoreRole.Reviewer);
        Assert.Null(ResultRules.Final(scores, new RoundGradingConfig()));
    }

    [Fact]
    public void Pdr066ExampleFlagsOnlyTheChairScore()
    {
        // Hệ số 1:1:2:2, CBHD 8, CBPB 8, CTHĐ 5, TKHĐ 7 → Điểm KL 7,3; chỉ CTHĐ lệch 2,33.
        var scores = new Dictionary<ScoreRole, decimal>
            { [ScoreRole.Chair] = 5, [ScoreRole.Secretary] = 7, [ScoreRole.Supervisor] = 8, [ScoreRole.Reviewer] = 8 };
        var deviation = Assert.Single(ResultRules.Deviations(scores, new RoundGradingConfig()));
        Assert.Equal(ScoreRole.Chair, deviation.Role);
        Assert.Equal(2.33m, deviation.Diff);
        Assert.Equal(7.3m, ResultRules.Final(scores, new RoundGradingConfig()));
    }
}
