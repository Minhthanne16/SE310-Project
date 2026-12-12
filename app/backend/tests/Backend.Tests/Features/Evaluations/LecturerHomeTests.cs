using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Application.Councils;
using Backend.Application.Statistics;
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

// D05 (PDR-071): trang chủ Giảng viên gộp việc cần làm, thay đổi mới nhất và lịch hội đồng, theo handler thật trên SQLite.
public sealed class LecturerHomeTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    public LecturerHomeTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
        services.AddScoped<ISubmissionRepository, Backend.Infrastructure.Repositories.Submissions.SubmissionRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<IOutlineRepository, Backend.Infrastructure.Repositories.Topics.OutlineRepository>();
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

    // Đợt đang diễn ra, A/B/C/D đều là giảng viên của đợt; chấm điểm đến 10/12, gửi đề tài đến 02/12.
    private async Task<ScoreWorld> Prepare(int loadMin = 0)
    {
        var w = await NewWorld();
        await Db(async db =>
        {
            var round = await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId);
            round.LecturerLoadMin = loadMin;
            foreach (var id in new[] { w.A, w.B, w.C, w.D, w.E })
                db.RoundParticipants.Add(new RoundParticipant { RoundId = w.RoundId, UserId = id, Kind = ParticipantKind.Lecturer });
            db.RoundMilestones.Add(new RoundMilestone { RoundId = w.RoundId, Key = MilestoneKey.TopicSubmission, StartDate = new DateOnly(2026, 11, 20), EndDate = new DateOnly(2026, 12, 2) });
            db.RoundMilestones.Add(new RoundMilestone { RoundId = w.RoundId, Key = MilestoneKey.Grading, StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 10) });
            await db.SaveChangesAsync();
        });
        return w;
    }

    private async Task<LecturerHomeDto> Home(Guid lecturer) => (await Send(new GetLecturerHomeQuery(lecturer))).Response.Data!;

    [Fact]
    public async Task SupervisorSeesTheRoundWithRoleLabelAndTheMissingSheetsWithTheirDeadline()
    {
        var w = await Prepare(loadMin: 3);

        var home = await Home(w.A);

        var round = Assert.Single(home.Rounds);
        Assert.Equal((w.RoundId, 1, 3), (round.RoundId, round.TopicCount, round.LoadMin));
        Assert.Equal(["HD", "PB", "HĐ"], round.Roles);
        Assert.Equal(
            [("BelowMin", "2026-12-02"), ("ScoreMissing", "2026-12-10")],
            home.Tasks.Select(t => (t.Kind, t.DueDate!)));
        Assert.Contains("2 sinh viên", home.Tasks.Single(t => t.Kind == "ScoreMissing").Text);
        Assert.All(home.Tasks, t => Assert.Equal("HD", t.Role));
    }

    [Fact]
    public async Task TaskDisappearsOnceTheSheetsAreSaved()
    {
        var w = await Prepare();
        foreach (var student in w.Students)
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.A, student, ScoreRole.Supervisor, 8m)).Status);

        var home = await Home(w.A);

        Assert.DoesNotContain(home.Tasks, t => t.Kind == "ScoreMissing");
    }

    [Fact]
    public async Task ReviewerSeesTheirSheetAndTheFreshAssignment()
    {
        var w = await Prepare();

        var home = await Home(w.B);

        var task = Assert.Single(home.Tasks, t => t.Kind == "ScoreMissing");
        Assert.Equal(("PB", "/gv/phan-bien"), (task.Role, task.Target));
        var change = Assert.Single(home.Changes);
        Assert.Contains("phân công phản biện", change.Text);
        Assert.Equal(["PB"], Assert.Single(home.Rounds).Roles.Where(r => r == "PB"));
    }

    [Fact]
    public async Task CouncilMemberSeesTheUpcomingDefenseAndAnUninvolvedLecturerSeesNothing()
    {
        var w = await Prepare();

        var chair = await Home(w.C);
        var outsider = await Home(w.E);

        var council = Assert.Single(chair.Councils);
        Assert.Equal(("chair", "2026-12-20", 1), (council.MyRole, council.Date, council.TopicCount));
        Assert.Empty(outsider.Tasks);
        Assert.Empty(outsider.Changes);
        Assert.Empty(outsider.Councils);
    }

    [Fact]
    public async Task OwnDeviatingScoreIsFlaggedAndFinishedRoundsAreIgnored()
    {
        var w = await Prepare();
        // Phiếu điểm ghi thẳng vào database: HD 2 điểm, ba người còn lại 9 điểm.
        await Db(db =>
        {
            foreach (var student in w.Students)
                foreach (var (role, grader, score) in new[] { (ScoreRole.Supervisor, w.A, 2m), (ScoreRole.Reviewer, w.B, 9m), (ScoreRole.Chair, w.C, 9m), (ScoreRole.Secretary, w.D, 9m) })
                    db.ScoreSheets.Add(new ScoreSheet
                    {
                        TopicId = w.TopicId, StudentId = student, Role = role, GraderId = grader, EnteredById = grader,
                        TemplateId = w.Templates[ScoreRules.TemplateRole(role)].Id, Total = score, MaxScore = 10, Score = score,
                        CouncilId = role is ScoreRole.Chair or ScoreRole.Secretary ? w.CouncilId : null
                    });
            return db.SaveChangesAsync();
        });

        var home = await Home(w.A);
        Assert.Contains(home.Tasks, t => t.Kind == "ScoreDeviation" && t.Role == "HD");

        await Db(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).Status = RoundStatus.Finished;
            await db.SaveChangesAsync();
        });
        Assert.Empty((await Home(w.A)).Rounds);
    }
}
