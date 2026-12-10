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
        services.AddScoped<IReminderRepository, Backend.Infrastructure.Repositories.Notifications.ReminderRepository>();
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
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

    private Func<Task<TopicResult<ScoreBoardDto>>> Save(ScoreWorkflowTests.World w, Guid actor, ScoreWorkflowTests.TopicInfo t, ScoreRole role,
        decimal total, int student = 0) =>
        () => Send(new SaveScoreSheetCommand(actor, t.Id, t.Students[student], role.ToString(),
            new ScoreSheetInputDto { Items = ScoreWorkflowTests.Items(w, total) }));

    // Trạng thái đề tài tính lại trong khóa dòng đề tài: bốn phiếu lưu song song (hai sinh viên) không để đề tài kẹt ở
    // Đang cho điểm vì mỗi lần lưu chỉ thấy phiếu cũ.
    [PostgresFact]
    public async Task ConcurrentSheetsAreAllKeptAndStatusReflectsEverySheet()
    {
        var (w, t) = await Setup(2);
        foreach (var i in new[] { 0, 1 })
        {
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.A, t, ScoreRole.Supervisor, 8, i)()).Status);
            Assert.Equal(TopicResultStatus.Ok, (await Save(w, w.B, t, ScoreRole.Reviewer, 8, i)()).Status);
        }

        var results = await Race(Save(w, w.D, t, ScoreRole.Chair, 8, 0), Save(w, w.D, t, ScoreRole.Secretary, 8, 0),
            Save(w, w.D, t, ScoreRole.Chair, 8, 1), Save(w, w.D, t, ScoreRole.Secretary, 8, 1));

        Assert.All(results, r => Assert.Equal(TopicResultStatus.Ok, r.Status));
        Assert.Equal(8, await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == t.Id)));
        Assert.Equal(TopicStatus.Graded, await Query(db => db.ThesisTopics.Where(x => x.Id == t.Id).Select(x => x.Status).SingleAsync()));
    }

    // Sửa phiếu đua với xác nhận: bản xác nhận phải ghi đúng điểm đang lưu, và sau xác nhận không sửa lọt được nữa.
    [PostgresFact]
    public async Task EditingASheetNeverSlipsPastAConfirmation()
    {
        for (var i = 0; i < 6; i++)
        {
            var (w, t) = await Setup();
            foreach (var (actor, role) in new[] { (w.A, ScoreRole.Supervisor), (w.B, ScoreRole.Reviewer), (w.D, ScoreRole.Chair), (w.D, ScoreRole.Secretary) })
                Assert.Equal(TopicResultStatus.Ok, (await Save(w, actor, t, role, 8)()).Status);

            var edit = Send(new SaveScoreSheetCommand(w.A, t.Id, t.Students[0], "Supervisor",
                new ScoreSheetInputDto { Version = 1, Items = ScoreWorkflowTests.Items(w, 9) }));
            var confirm = Send(new ConfirmResultsCommand(w.Staff, [t.Id]));
            await Task.WhenAll(edit, confirm);

            Assert.True((await confirm).Response.Data!.Single().Ok);
            var saved = (await edit).Status == TopicResultStatus.Ok;
            var detail = await Query(db => db.TopicHistoryEntries
                .Where(h => h.TopicId == t.Id && h.Action == "Xác nhận kết quả").Select(h => h.Detail!).SingleAsync());
            // (8 + 8 + 2 × 9 + 2 × 8) / 6 = 8.33 nếu sửa kịp trước xác nhận.
            Assert.Contains(saved ? "8.33" : "8.00", detail);
            Assert.Equal(TopicStatus.Confirmed, await Query(db => db.ThesisTopics.Where(x => x.Id == t.Id).Select(x => x.Status).SingleAsync()));
        }
    }

    [PostgresFact]
    public async Task RepeatedConcurrentConfirmAndPublishRecordOnce()
    {
        var (w, t) = await Setup(2);
        foreach (var i in new[] { 0, 1 })
            foreach (var (actor, role) in new[] { (w.A, ScoreRole.Supervisor), (w.B, ScoreRole.Reviewer), (w.D, ScoreRole.Chair), (w.D, ScoreRole.Secretary) })
                Assert.Equal(TopicResultStatus.Ok, (await Save(w, actor, t, role, 8, i)()).Status);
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
