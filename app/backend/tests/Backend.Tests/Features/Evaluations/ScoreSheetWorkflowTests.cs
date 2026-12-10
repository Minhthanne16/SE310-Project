using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Application.Councils;
using Backend.Application;
using Backend.Application.Evaluations;
using Backend.Application.Reviewers;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// P07-S01: nhập phiếu theo phân công, chạy handler thật trên repository EF Core thật (SQLite trong bộ nhớ).
// PDR-022/023/024/026/035/049/050/066.
public sealed class ScoreSheetWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    public ScoreSheetWorkflowTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<ICouncilRepository, CouncilRepository>();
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

    private async Task<ScoreWorld> NewWorld(bool finalReport = true, bool council = true, bool assignTemplates = true)
    {
        ScoreWorld w = null!;
        await Db(async db => w = await ScoreSeed.SeedAsync(db, finalReport, council, assignTemplates));
        return w;
    }

    private static List<ScoreItemInputDto> Items(EvaluationTemplate template, params decimal?[] scores) => ScoreSeed.Items(template, scores);
    private static TopicSubmission Submission(Guid topicId, Guid studentId, SubmissionKind kind) => ScoreSeed.Submission(topicId, studentId, kind);
    private static EvaluationTemplate NewTemplate(string name) => ScoreSeed.NewTemplate(name);

    private Task<TopicResult<ScoreBoardDto>> Save(ScoreWorld w, Guid actor, Guid student, ScoreRole role, decimal score, int? version = null) =>
        Send(new SaveScoreSheetCommand(actor, w.TopicId, student, role.ToString(),
            new ScoreSheetInputDto { Version = version, Items = ScoreSeed.ItemsFor(w.Templates[ScoreRules.TemplateRole(role)], score) }));

    private async Task<ScoreBoardDto> Board(ScoreWorld w, Guid viewer, UserRole role = UserRole.Lecturer) =>
        (await Send(new GetScoreBoardQuery(viewer, role, w.TopicId))).Response.Data!;

    private static ScoreEntryDto Entry(ScoreBoardDto board, Guid student, ScoreRole role) =>
        board.Entries.Single(e => e.StudentId == student && e.Role == role.ToString());

    [Fact]
    public async Task TwoStudentsOfOneGroupGetTheirOwnSupervisorSheetWithFullTrace()
    {
        var w = await NewWorld();

        var first = await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8.5m);
        var second = await Save(w, w.A, w.S2, ScoreRole.Supervisor, 6m);

        Assert.Equal(TopicResultStatus.Ok, first.Status);
        Assert.Equal(TopicResultStatus.Ok, second.Status);
        var board = second.Response.Data!;
        var sheet1 = Entry(board, w.S1, ScoreRole.Supervisor).Sheet!;
        var sheet2 = Entry(board, w.S2, ScoreRole.Supervisor).Sheet!;
        Assert.Equal(8.5m, sheet1.Score);
        Assert.Equal(6m, sheet2.Score);
        // Ai chấm, ai nhập, thời điểm và bản mẫu (dòng 20).
        Assert.Equal(w.A, sheet1.Grader.Id);
        Assert.Equal(w.A, sheet1.EnteredBy.Id);
        Assert.Equal(w.Templates[GradingRole.Supervisor].Id, sheet1.TemplateId);
        Assert.Equal(w.Templates[GradingRole.Supervisor].Name, sheet1.TemplateName);
        Assert.NotEqual(default, sheet1.CreatedAt);
        Assert.Equal(ScoreSheetActions.Created, Assert.Single(sheet1.History).Action);
        // PDR-049: phiếu đầu tiên chuyển đề tài sang `Đang cho điểm` và ghi lịch sử.
        Assert.Equal("Đang cho điểm", board.TopicStatus);
        Assert.Equal(1, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.TopicId == w.TopicId && h.Action == "Bắt đầu cho điểm")));
    }

    // PDR-072: mỗi SV có đủ HD/PB/CT/TK riêng, với nhóm 1, 2 hoặc 3 người; SV ngoài nhóm bị chặn.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task EveryMemberGetsFourSheetsOfTheirOwn(int size)
    {
        ScoreWorld w = null!;
        await Db(async db => w = await ScoreSeed.SeedAsync(db, students: size));

        foreach (var (student, i) in w.Students.Select((s, i) => (s, i)))
        {
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.A, student, ScoreRole.Supervisor, 8m)).Status);
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.B, student, ScoreRole.Reviewer, 8m)).Status);
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.D, student, ScoreRole.Chair, 7m + i * 0.5m)).Status);
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.D, student, ScoreRole.Secretary, 8.5m)).Status);
        }
        var outsider = await Save(w, w.A, w.E, ScoreRole.Supervisor, 8m);

        Assert.NotEqual(TopicResultStatus.Ok, outsider.Status);
        var board = await Board(w, w.Staff, UserRole.AcademicAffairs);
        foreach (var (student, i) in w.Students.Select((s, i) => (s, i)))
        {
            Assert.Equal(7m + i * 0.5m, Entry(board, student, ScoreRole.Chair).Sheet!.Score);
            Assert.Equal(8.5m, Entry(board, student, ScoreRole.Secretary).Sheet!.Score);
        }
        Assert.Equal(size * 4, await Read(db => db.ScoreSheets.CountAsync()));
        Assert.Equal("Đã cho điểm", board.TopicStatus);
    }

    [Fact]
    public async Task IncompleteOrOutOfRangeSheetIsNotSaved()
    {
        var w = await NewWorld();
        var template = w.Templates[GradingRole.Supervisor];

        var missing = await Send(new SaveScoreSheetCommand(w.A, w.TopicId, w.S1, "Supervisor",
            new ScoreSheetInputDto { Items = Items(template, 2m, null, 5m) }));
        var over = await Send(new SaveScoreSheetCommand(w.A, w.TopicId, w.S1, "Supervisor",
            new ScoreSheetInputDto { Items = Items(template, 2m, 2m, 6.5m) }));

        Assert.Equal(TopicResultStatus.Invalid, missing.Status);
        Assert.Contains("Chưa chấm hạng mục \"Kết quả\" (tiêu chí \"Nội dung\").", missing.Response.Errors!);
        Assert.Equal(TopicResultStatus.Invalid, over.Status);
        Assert.Contains("Điểm hạng mục \"Báo cáo\" phải từ 0 đến 6.", over.Response.Errors!);
        Assert.Equal(0, await Read(db => db.ScoreSheets.CountAsync()));
        Assert.Equal(TopicStatus.InProgress, await Read(db => db.ThesisTopics.Select(t => t.Status).SingleAsync()));
    }

    [Fact]
    public async Task LecturersOutsideTheirRoleCannotEnterScores()
    {
        var w = await NewWorld();

        var outsider = await Save(w, w.E, w.S1, ScoreRole.Supervisor, 8m);
        var reviewerAsSupervisor = await Save(w, w.B, w.S1, ScoreRole.Supervisor, 8m);
        var supervisorAsSecretary = await Save(w, w.A, w.S1, ScoreRole.Secretary, 8m);

        Assert.Equal(TopicResultStatus.NotFound, outsider.Status);
        Assert.Equal(TopicResultStatus.Forbidden, reviewerAsSupervisor.Status);
        Assert.Equal(ScoreSheetPolicy.NotYourRoleMessage, reviewerAsSupervisor.Response.Message);
        Assert.Equal(TopicResultStatus.Forbidden, supervisorAsSecretary.Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new GetScoreBoardQuery(w.E, UserRole.Lecturer, w.TopicId))).Status);
        Assert.Equal(0, await Read(db => db.ScoreSheets.CountAsync()));
    }

    [Fact]
    public async Task ReviewerWaitsForTheFinalReportButNotForMidtermOrFinalisedThesis()
    {
        var w = await NewWorld(finalReport: false);

        var blocked = await Save(w, w.B, w.S1, ScoreRole.Reviewer, 7m);
        Assert.Equal(TopicResultStatus.Conflict, blocked.Status);
        Assert.Equal(ReviewerRules.NoFinalMessage, blocked.Response.Message);
        Assert.Equal(ReviewerRules.NoFinalMessage, Entry(await Board(w, w.B), w.S1, ScoreRole.Reviewer).Blocker);
        Assert.Null(await Read(db => db.ThesisTopics.Select(t => t.ReviewerFirstScoredAt).SingleAsync()));

        // Chỉ có báo cáo cuối kỳ: không có giữa kỳ, chưa chốt bản cuối.
        await Db(async db => { db.TopicSubmissions.Add(Submission(w.TopicId, w.S1, SubmissionKind.Final)); await db.SaveChangesAsync(); });
        var saved = await Save(w, w.B, w.S1, ScoreRole.Reviewer, 7m);

        Assert.Equal(TopicResultStatus.Ok, saved.Status);
        Assert.True(Entry(saved.Response.Data!, w.S2, ScoreRole.Reviewer).CanSave);
    }

    [Fact]
    public async Task FirstReviewerSheetLocksChangingTheReviewer()
    {
        var w = await NewWorld();

        Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.B, w.S1, ScoreRole.Reviewer, 7m)).Status);

        Assert.NotNull(await Read(db => db.ThesisTopics.Select(t => t.ReviewerFirstScoredAt).SingleAsync()));
        var outcome = await Read(db => new ReviewerRepository(db).AssignAsync(w.TopicId, w.E, w.B, w.Staff, DateTime.UtcNow,
            new TopicHistoryEntry { TopicId = w.TopicId, Category = "Phân công", Action = "Đổi phản biện" }, []));
        Assert.Equal(ReviewerAssignOutcome.Locked, outcome);
        Assert.Equal(w.B, await Read(db => db.ThesisTopics.Select(t => t.ReviewerId).SingleAsync()));
    }

    [Fact]
    public async Task SecretaryEntersTwoSeparateCouncilSheetsOnTheSameTemplate()
    {
        var w = await NewWorld();

        var chairSheet = await Save(w, w.D, w.S1, ScoreRole.Chair, 6m);
        var secretarySheet = await Save(w, w.D, w.S1, ScoreRole.Secretary, 7.5m);

        Assert.Equal(TopicResultStatus.Ok, chairSheet.Status);
        Assert.Equal(TopicResultStatus.Ok, secretarySheet.Status);
        var board = secretarySheet.Response.Data!;
        var ct = Entry(board, w.S1, ScoreRole.Chair).Sheet!;
        var tk = Entry(board, w.S1, ScoreRole.Secretary).Sheet!;
        Assert.NotEqual(ct.Id, tk.Id);
        Assert.Equal(6m, ct.Score);
        Assert.Equal(7.5m, tk.Score);
        Assert.Equal(w.Templates[GradingRole.Committee].Id, ct.TemplateId);
        Assert.Equal(ct.TemplateId, tk.TemplateId);
        Assert.Equal(w.C, ct.Grader.Id);
        Assert.Equal(w.D, tk.Grader.Id);
        Assert.Equal(w.D, ct.EnteredBy.Id);
        // Dấu khóa PDR-018/020 của hội đồng.
        Assert.NotNull(await Read(db => db.DefenseCouncils.Select(c => c.FirstScoredAt).SingleAsync()));
    }

    // PDR-018/019/020: một phiếu hội đồng thật (một SV) khóa thay người, sửa giờ/phòng và hủy; chỉ còn đính chính.
    [Fact]
    public async Task ARealCouncilSheetLocksTheScheduleAndLeavesOnlyCorrections()
    {
        var w = await NewWorld();
        Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.D, w.S1, ScoreRole.Chair, 6m)).Status);

        var update = await Send(new UpdateCouncilCommand(w.Staff, w.CouncilId, new CouncilInputDto
        {
            RoundId = w.RoundId, Name = "HĐ đổi", ChairId = w.E, SecretaryId = w.D, Date = "2026-12-21", Room = "B9",
            Reason = "Đổi phòng", ExpectedVersion = 1,
            Slots = [new CouncilSlotInputDto { TopicId = w.TopicId, Start = "09:00", End = "09:45" }]
        }));
        var cancel = await Send(new CancelCouncilCommand(w.Staff, w.CouncilId, new CouncilReasonInputDto { Reason = "Hủy" }));
        var correction = await Send(new AddCouncilCorrectionCommand(w.Staff, w.CouncilId,
            new CouncilCorrectionInputDto { Content = "Bảo vệ thực tế ở phòng B9", Reason = "Đổi phòng đột xuất" }));

        Assert.Equal(TopicResultStatus.Conflict, update.Status);
        Assert.Equal(CouncilRules.ScoredMessage, update.Response.Message);
        Assert.Equal(TopicResultStatus.Conflict, cancel.Status);
        Assert.Equal(CouncilRules.ScoredMessage, cancel.Response.Message);
        Assert.Contains(correction.Status, new[] { TopicResultStatus.Ok, TopicResultStatus.Created });
        var stored = await Read(db => db.DefenseCouncils.AsNoTracking().SingleAsync(c => c.Id == w.CouncilId));
        Assert.Equal((w.C, w.D, new DateOnly(2026, 12, 20), CouncilStatus.Published),
            (stored.ChairId, stored.SecretaryId, stored.DefenseDate, stored.Status));
        var sheet = await Read(db => db.ScoreSheets.AsNoTracking().SingleAsync());
        Assert.Equal(w.C, sheet.GraderId);
    }

    [Fact]
    public async Task ChairOnlyViewsUntilTheCouncilScoreDeviates()
    {
        var w = await NewWorld();

        var chairEnters = await Save(w, w.C, w.S1, ScoreRole.Chair, 5m);
        Assert.Equal(TopicResultStatus.Forbidden, chairEnters.Status);
        Assert.Equal(ScoreSheetPolicy.ChairOnlyEditsDeviationMessage, chairEnters.Response.Message);

        // PDR-066: CBHD 8, CBPB 8, CTHĐ 5, TKHĐ 7 → CTHĐ lệch (Điểm KL ≈ 7,33).
        await Save(w, w.D, w.S1, ScoreRole.Chair, 5m);
        await Save(w, w.D, w.S1, ScoreRole.Secretary, 7m);
        await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);
        var beforeFourth = Entry(await Board(w, w.C), w.S1, ScoreRole.Chair);
        Assert.False(beforeFourth.CanSave);
        Assert.Equal(ScoreSheetPolicy.ChairOnlyEditsDeviationMessage, beforeFourth.Blocker);

        await Save(w, w.B, w.S1, ScoreRole.Reviewer, 8m);
        var board = await Board(w, w.C);
        Assert.Equal(["Chair"], board.Students.Single(s => s.Id == w.S1).DeviatedRoles);
        Assert.True(Entry(board, w.S1, ScoreRole.Chair).CanSave);
        Assert.True(Entry(board, w.S1, ScoreRole.Secretary).CanSave);
        Assert.False(Entry(board, w.S2, ScoreRole.Chair).CanSave);

        var fixedByChair = await Save(w, w.C, w.S1, ScoreRole.Chair, 7m, version: 1);
        Assert.Equal(TopicResultStatus.Ok, fixedByChair.Status);
        var ct = Entry(fixedByChair.Response.Data!, w.S1, ScoreRole.Chair).Sheet!;
        Assert.Equal(w.C, ct.EnteredBy.Id);
        Assert.Equal(w.C, ct.History.First().Actor.Id);
        Assert.Empty(fixedByChair.Response.Data!.Students.Single(s => s.Id == w.S1).DeviatedRoles);
    }

    [Fact]
    public async Task EditingKeepsEveryChangeAndRejectsAStaleVersion()
    {
        var w = await NewWorld();
        await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);

        var edited = await Save(w, w.A, w.S1, ScoreRole.Supervisor, 9m, version: 1);
        var stale = await Save(w, w.A, w.S1, ScoreRole.Supervisor, 5m, version: 1);
        var duplicate = await Save(w, w.A, w.S1, ScoreRole.Supervisor, 5m);

        Assert.Equal(TopicResultStatus.Ok, edited.Status);
        var sheet = Entry(edited.Response.Data!, w.S1, ScoreRole.Supervisor).Sheet!;
        Assert.Equal(2, sheet.Version);
        Assert.Equal(9m, sheet.Score);
        Assert.Equal(2, sheet.History.Count);
        Assert.Equal(ScoreSheetActions.Updated, sheet.History[0].Action);
        Assert.Equal(8m, sheet.History[0].PreviousScore);
        Assert.Equal(9m, sheet.History[0].NewScore);
        Assert.Equal("Báo cáo: 4 → 5", sheet.History[0].Detail);
        Assert.Equal(TopicResultStatus.Conflict, stale.Status);
        Assert.Equal(ScoreSheetPolicy.VersionConflictMessage, stale.Response.Message);
        Assert.Equal(TopicResultStatus.Conflict, duplicate.Status);
        Assert.Equal(ScoreSheetPolicy.AlreadyExistsMessage, duplicate.Response.Message);
        Assert.Equal(9m, await Read(db => db.ScoreSheets.Select(s => s.Score).SingleAsync()));
    }

    [Theory]
    [InlineData(TopicStatus.Confirmed, ScoreSheetPolicy.ConfirmedMessage)]
    [InlineData(TopicStatus.Completed, ScoreSheetPolicy.PublishedMessage)]
    [InlineData(TopicStatus.Ineligible, ScoreSheetPolicy.IneligibleMessage)]
    public async Task ConfirmedOrEndedTopicLocksEverySheet(TopicStatus status, string message)
    {
        var w = await NewWorld();
        await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);
        await Db(async db => { (await db.ThesisTopics.SingleAsync()).Status = status; await db.SaveChangesAsync(); });

        var edit = await Save(w, w.A, w.S1, ScoreRole.Supervisor, 9m, version: 1);

        Assert.Equal(TopicResultStatus.Conflict, edit.Status);
        Assert.Equal(message, edit.Response.Message);
        var board = await Board(w, w.A);
        Assert.Equal(message, board.LockedReason);
        Assert.All(board.Entries, e => Assert.False(e.CanSave));
        Assert.Equal(8m, await Read(db => db.ScoreSheets.Select(s => s.Score).SingleAsync()));
    }

    [Fact]
    public async Task StaffSeesEverySheetReadOnlyAndStudentsSeeNothingBeforePublication()
    {
        var w = await NewWorld();
        await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);

        var staff = await Board(w, w.Staff, UserRole.AcademicAffairs);
        var student = await Send(new GetScoreBoardQuery(w.S1, UserRole.Student, w.TopicId));

        Assert.Equal(8, staff.Entries.Count);
        Assert.All(staff.Entries, e => { Assert.False(e.CanSave); Assert.Null(e.Blocker); });
        Assert.Equal(8m, Entry(staff, w.S1, ScoreRole.Supervisor).Sheet!.Score);
        Assert.Equal(3, staff.Templates.Count);
        Assert.Equal(TopicResultStatus.Forbidden, student.Status);
    }

    [Fact]
    public async Task CouncilAndTemplateMustExistBeforeEnteringScores()
    {
        var w = await NewWorld(council: false, assignTemplates: false);

        var supervisor = await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);
        var secretary = await Save(w, w.D, w.S1, ScoreRole.Secretary, 8m);

        Assert.Equal(TopicResultStatus.Conflict, supervisor.Status);
        Assert.Equal(ScoreSheetPolicy.TemplateMissingMessage(GradingRole.Supervisor), supervisor.Response.Message);
        // Thư ký chưa được xếp hội đồng nào của đề tài thì không thấy đề tài.
        Assert.Equal(TopicResultStatus.NotFound, secretary.Status);
    }

    [Fact]
    public async Task FinishedRoundRejectsAssigningAndUnassigningTemplates()
    {
        var w = await NewWorld();
        Guid otherId = default;
        await Db(async db =>
        {
            var other = NewTemplate($"Mẫu khác {Guid.NewGuid():N}");
            db.EvaluationTemplates.Add(other);
            (await db.ThesisRounds.SingleAsync()).Status = RoundStatus.Finished;
            await db.SaveChangesAsync();
            otherId = other.Id;
        });
        var current = w.Templates[GradingRole.Reviewer].Id;

        var swap = await Send(new AssignEvaluationTemplateCommand(w.RoundKey, "Reviewer", otherId));
        var same = await Send(new AssignEvaluationTemplateCommand(w.RoundKey, "Reviewer", current));
        var unassign = await Send(new UnassignEvaluationTemplateCommand(w.RoundKey, "Reviewer"));

        Assert.All(new[] { swap.Status, same.Status, unassign.Status }, s => Assert.Equal(EvaluationResultStatus.Conflict, s));
        Assert.Equal("Đợt đã kết thúc nên không gán hoặc gỡ mẫu phiếu được.", swap.Response.Message);
        Assert.Equal(swap.Response.Message, unassign.Response.Message);
        Assert.Equal(current, await Read(db => db.EvaluationTemplateAssignments
            .Where(a => a.Role == GradingRole.Reviewer).Select(a => a.TemplateId).SingleAsync()));
    }

    // PDR-028: đóng mẫu chỉ chặn gán mới; đợt đã gán vẫn chấm bằng đúng phiên bản đó.
    [Fact]
    public async Task ClosedTemplateStillScoresTheRoundThatAlreadyUsesIt()
    {
        var w = await NewWorld();
        var template = w.Templates[GradingRole.Supervisor];
        await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);
        var closed = await Send(new ChangeEvaluationTemplateStatusCommand(template.Id, "Closed"));

        var second = await Save(w, w.A, w.S2, ScoreRole.Supervisor, 7m);

        Assert.Equal(EvaluationResultStatus.Ok, closed.Status);
        Assert.Equal(TopicResultStatus.Ok, second.Status);
        Assert.Equal(template.Id, Entry(second.Response.Data!, w.S2, ScoreRole.Supervisor).Sheet!.TemplateId);
        Assert.Equal(8m, Entry(second.Response.Data!, w.S1, ScoreRole.Supervisor).Sheet!.Score);
    }

    // PDR-035: đợt đã gán mẫu thang 100 từ trước vẫn chấm; phiếu giữ điểm gốc và quy về thang 10 như cũ.
    [Fact]
    public async Task LegacyHundredPointTemplateAlreadyAssignedStillScoresOnTheTenScale()
    {
        var w = await NewWorld();
        var template = w.Templates[GradingRole.Supervisor];
        await Db(async db =>
        {
            var stored = await db.EvaluationTemplates.Include(t => t.Criteria).ThenInclude(c => c.SubCriteria)
                .SingleAsync(t => t.Id == template.Id);
            stored.MaxScore *= 10;
            foreach (var criterion in stored.Criteria)
            {
                criterion.MaxScore *= 10;
                foreach (var item in criterion.SubCriteria) item.MaxScore *= 10;
            }
            await db.SaveChangesAsync();
        });

        var saved = await Send(new SaveScoreSheetCommand(w.A, w.TopicId, w.S1, "Supervisor",
            new ScoreSheetInputDto { Items = Items(template, 15m, 20m, 50m) }));

        Assert.Equal(TopicResultStatus.Ok, saved.Status);
        var sheet = await Read(db => db.ScoreSheets.AsNoTracking().SingleAsync());
        Assert.Equal((85m, 100m, 8.5m, w.A), (sheet.Total, sheet.MaxScore, sheet.Score, sheet.GraderId));
    }

    [Fact]
    public async Task FirstSheetOfARoleLocksTheTemplateVersionOfThatRoleOnly()
    {
        var w = await NewWorld();
        Guid newTemplateId = default;
        await Db(async db =>
        {
            var template = NewTemplate($"Mẫu mới {Guid.NewGuid():N}");
            db.EvaluationTemplates.Add(template);
            await db.SaveChangesAsync();
            newTemplateId = template.Id;
        });
        await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m);

        var swapSupervisor = await Send(new AssignEvaluationTemplateCommand(w.RoundKey, "Supervisor", newTemplateId));
        var removeSupervisor = await Send(new UnassignEvaluationTemplateCommand(w.RoundKey, "Supervisor"));
        var swapCommittee = await Send(new AssignEvaluationTemplateCommand(w.RoundKey, "Committee", newTemplateId));

        Assert.Equal(EvaluationResultStatus.Conflict, swapSupervisor.Status);
        Assert.Equal(EvaluationResultStatus.Conflict, removeSupervisor.Status);
        Assert.Equal(EvaluationResultStatus.Ok, swapCommittee.Status);
        Assert.Equal(w.Templates[GradingRole.Supervisor].Id, await Read(db => db.EvaluationTemplateAssignments
            .Where(a => a.Role == GradingRole.Supervisor).Select(a => a.TemplateId).SingleAsync()));
    }
}
