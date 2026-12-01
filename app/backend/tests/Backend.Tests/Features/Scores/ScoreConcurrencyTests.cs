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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// P07 — đồng thời trên PostgreSQL thật (migration AddScoreSheetsAndResults): lưu hai phiếu cùng lúc, phiếu PB đầu tiên đua
// với đổi GVPB (PDR-023), phiếu đầu tiên đua với đổi mẫu (PDR-026), xác nhận/công bố lặp đồng thời (PDR-049).
// Chỉ chạy khi đặt QLKLTN_TEST_POSTGRES.
public sealed class ScoreConcurrencyTests : IAsyncLifetime
{
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return;

        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        var testConnection = new NpgsqlConnectionStringBuilder(server) { Database = _database, MaxPoolSize = 50 }.ConnectionString;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(testConnection));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        services.AddScoped<ICouncilRepository, CouncilRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddSingleton<IDocumentStorage>(new InMemoryAvatarStorage());
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_provider is null) return;
        await _provider.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(_adminConnection);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = _provider!.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task<T> Query<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider!.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static async Task<T[]> Race<T>(params Func<Task<T>>[] actions)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = actions.Select(async action => { await gate.Task; return await action(); }).ToArray();
        gate.SetResult();
        return await Task.WhenAll(tasks);
    }

    private async Task<(ScoreWorkflowTests.World W, ScoreWorkflowTests.TopicInfo T)> Setup(int students = 1)
    {
        var w = await Query(ScoreWorkflowTests.SeedWorld);
        var t = await Query(db => ScoreWorkflowTests.SeedTopic(db, w, students));
        return (w, t);
    }

    private Func<Task<TopicResult<TopicScoresDto>>> Save(ScoreWorkflowTests.World w, Guid actor, ScoreWorkflowTests.TopicInfo t, string role, decimal total) =>
        () => Send(new SaveScoreSheetCommand(actor, t.Id, new SaveScoreSheetDto
            { StudentId = t.Students[0], Role = role, Items = ScoreWorkflowTests.Items(w, total) }));

    [PostgresFact]
    public async Task ConcurrentSheetsOfOneStudentAreAllKeptAndStatusReflectsAllFour()
    {
        var (w, t) = await Setup();

        var results = await Race(Save(w, w.A, t, "CBHD", 8), Save(w, w.B, t, "CBPB", 8), Save(w, w.D, t, "CTHĐ", 8), Save(w, w.D, t, "TKHĐ", 8));

        Assert.All(results, r => Assert.Equal(TopicResultStatus.Ok, r.Status));
        Assert.Equal(4, await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == t.Id)));
        Assert.Equal(TopicStatus.Graded, await Query(db => db.ThesisTopics.Where(x => x.Id == t.Id).Select(x => x.Status).SingleAsync()));
        // Lưu lại cùng phiếu đồng thời: chỉ mục duy nhất giữ một dòng mỗi vai trò.
        var again = await Race(Save(w, w.A, t, "CBHD", 7.5m), Save(w, w.A, t, "CBHD", 7));
        Assert.All(again, r => Assert.Equal(TopicResultStatus.Ok, r.Status));
        Assert.Equal(4, await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == t.Id)));
    }

    [PostgresFact]
    public async Task FirstReviewerSheetAndReviewerChangeHaveExactlyOneWinner()
    {
        var (w, t) = await Setup();

        var save = Save(w, w.B, t, "CBPB", 8);
        var change = () => Send(new AssignReviewerCommand(w.Staff, t.Id, new AssignReviewerInputDto { ReviewerId = w.E, ExpectedReviewerId = w.B }));
        var saveTask = Task.Run(save);
        var changeTask = Task.Run(change);
        await Task.WhenAll(saveTask, changeTask);

        var topic = await Query(db => db.ThesisTopics.AsNoTracking().SingleAsync(x => x.Id == t.Id));
        var sheets = await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == t.Id));
        if (saveTask.Result.Status == TopicResultStatus.Ok)
        {
            Assert.Equal(TopicResultStatus.Conflict, changeTask.Result.Status);
            Assert.Equal(w.B, topic.ReviewerId);
            Assert.NotNull(topic.ReviewerFirstScoredAt);
            Assert.Equal(1, sheets);
        }
        else
        {
            Assert.Equal(TopicResultStatus.Ok, changeTask.Result.Status);
            Assert.Equal(w.E, topic.ReviewerId);
            Assert.Null(topic.ReviewerFirstScoredAt);
            Assert.Equal(0, sheets);
        }
    }

    [PostgresFact]
    public async Task FirstSheetAndTemplateChangeNeverLeaveASheetOnAnUnassignedTemplate()
    {
        var (w, t) = await Setup();
        var newer = await Query(async db =>
        {
            var copy = new EvaluationTemplate { Name = $"Mẫu mới {Guid.NewGuid():N}", MaxScore = 10, Status = EvaluationTemplateStatus.Active,
                Criteria = [new EvaluationCriterion { Name = "Tổng", MaxScore = 10 }] };
            copy.NormalizedName = EvaluationTemplate.NormalizeName(copy.Name);
            db.EvaluationTemplates.Add(copy);
            await db.SaveChangesAsync();
            return copy.Id;
        });

        var saveTask = Task.Run(Save(w, w.A, t, "CBHD", 8));
        var changeTask = Task.Run(() => Send(new AssignEvaluationTemplateCommand(w.RoundId.ToString(), "Supervisor", newer)));
        await Task.WhenAll(saveTask, changeTask);

        var assigned = await Query(db => db.EvaluationTemplateAssignments
            .Where(a => a.RoundId == w.RoundId.ToString() && a.Role == GradingRole.Supervisor).Select(a => a.TemplateId).SingleAsync());
        var used = await Query(db => db.ScoreSheets.Where(s => s.TopicId == t.Id).Select(s => (Guid?)s.TemplateId).SingleOrDefaultAsync());
        // Đổi mẫu thắng trước: phiếu (nếu lưu được) phải theo mẫu mới; phiếu thắng trước: đổi mẫu bị chặn.
        if (changeTask.Result.Status == EvaluationResultStatus.Ok) Assert.True(used is null || used == newer);
        else Assert.Equal(w.TemplateId, assigned);
        if (used is { } u) Assert.Equal(assigned, u);
    }

    [PostgresFact]
    public async Task RepeatedConcurrentConfirmAndPublishRecordOnce()
    {
        var (w, t) = await Setup(2);
        foreach (var i in new[] { 0, 1 })
            foreach (var (actor, role) in new[] { (w.A, "CBHD"), (w.B, "CBPB"), (w.D, "CTHĐ"), (w.D, "TKHĐ") })
                Assert.Equal(TopicResultStatus.Ok, (await Send(new SaveScoreSheetCommand(actor, t.Id, new SaveScoreSheetDto
                    { StudentId = t.Students[i], Role = role, Items = ScoreWorkflowTests.Items(w, 8) }))).Status);
        await Query(async db =>
        {
            var id = await ScoreWorkflowTests.AddSubmission(db, t.Id, SubmissionKind.Thesis, t.Students[0]);
            (await db.ThesisTopics.SingleAsync(x => x.Id == t.Id)).FinalThesisSubmissionId = id;
            return await db.SaveChangesAsync();
        });

        var confirms = await Race(() => Send(new ConfirmResultsCommand(w.Staff, [t.Id])), () => Send(new ConfirmResultsCommand(w.Staff, [t.Id])));
        var publishes = await Race(() => Send(new PublishResultsCommand(w.Staff, [t.Id])), () => Send(new PublishResultsCommand(w.Staff, [t.Id])));

        Assert.Equal(1, confirms.Count(r => r.Response.Data!.Single().Ok));
        Assert.Equal(1, publishes.Count(r => r.Response.Data!.Single().Ok));
        var actions = await Query(db => db.TopicHistoryEntries.Where(h => h.TopicId == t.Id).Select(h => h.Action).ToListAsync());
        Assert.Equal(1, actions.Count(a => a == "Xác nhận kết quả"));
        Assert.Equal(1, actions.Count(a => a == "Công bố kết quả"));
        Assert.Equal(2, await Query(db => db.Notifications.CountAsync(n => n.Text.Contains("Đã công bố kết quả"))));
    }
}
