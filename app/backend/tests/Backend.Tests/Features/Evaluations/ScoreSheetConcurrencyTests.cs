using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Application.Councils;
using Backend.Application;
using Backend.Application.Evaluations;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// P07-S01 — đồng thời trên PostgreSQL thật: phiếu phản biện đầu tiên song song với đổi GVPB (PDR-023, PDR-062 mục 7),
// hai người cùng nhập một phiếu, phiếu đầu tiên song song với đổi mẫu (PDR-026). Chỉ chạy khi đặt QLKLTN_TEST_POSTGRES.
public sealed class ScoreSheetConcurrencyTests : IAsyncLifetime
{
    private const int Rounds = 8;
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
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        _provider = services.BuildServiceProvider();

        // Migration thật của ứng dụng, để kiểm đúng ràng buộc và chỉ mục của AddScoreSheets.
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

    private Task<ScoreWorld> Seed() => Query(db => ScoreSeed.SeedAsync(db));

    private Task<TopicResult<ScoreBoardDto>> Save(ScoreWorld w, Guid actor, Guid student, ScoreRole role, decimal score) =>
        Send(new SaveScoreSheetCommand(actor, w.TopicId, student, role.ToString(),
            new ScoreSheetInputDto { Items = ScoreSeed.ItemsFor(w.Templates[ScoreRules.TemplateRole(role)], score) }));

    [PostgresFact]
    public async Task FirstReviewerSheetAndReviewerChangeNeverBothWin()
    {
        for (var i = 0; i < Rounds; i++)
        {
            var w = await Seed();
            var gate = new TaskCompletionSource();
            var save = Task.Run(async () => { await gate.Task; return await Save(w, w.B, w.S1, ScoreRole.Reviewer, 7m); });
            var change = Task.Run(async () =>
            {
                await gate.Task;
                return await Query(db => new ReviewerRepository(db).AssignAsync(w.TopicId, w.E, w.B, w.Staff, DateTime.UtcNow,
                    new TopicHistoryEntry { TopicId = w.TopicId, Category = TopicHistoryCategories.Assignment, Action = "Đổi phản biện" }, []));
            });
            gate.SetResult();
            var (saved, changed) = (await save, await change);

            var topic = await Query(db => db.ThesisTopics.AsNoTracking().SingleAsync(t => t.Id == w.TopicId));
            var sheets = await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == w.TopicId));
            if (saved.Status == TopicResultStatus.Ok)
            {
                Assert.Equal(ReviewerAssignOutcome.Locked, changed);
                Assert.Equal(w.B, topic.ReviewerId);
                Assert.NotNull(topic.ReviewerFirstScoredAt);
                Assert.Equal(1, sheets);
            }
            else
            {
                Assert.Equal(ReviewerAssignOutcome.Done, changed);
                Assert.Equal(w.E, topic.ReviewerId);
                Assert.Null(topic.ReviewerFirstScoredAt);
                Assert.Equal(0, sheets);
            }
        }
    }

    // Phiếu hội đồng đầu tiên chạy đua với hủy lịch và thay Thư ký: không bao giờ cả hai cùng thắng.
    [PostgresFact]
    public async Task FirstCouncilSheetNeverCoexistsWithCancellingOrReplacingTheSecretary()
    {
        for (var i = 0; i < Rounds * 2; i++)
        {
            var cancels = i % 2 == 0;
            var w = await Seed();
            var gate = new TaskCompletionSource();
            var save = Task.Run(async () => { await gate.Task; return await Save(w, w.D, w.S1, ScoreRole.Chair, 7m); });
            var change = Task.Run(async () =>
            {
                await gate.Task;
                return await Query(db =>
                {
                    var councils = new CouncilRepository(db);
                    var now = DateTime.UtcNow;
                    var log = new DefenseCouncilLog { CouncilId = w.CouncilId, ActorUserId = w.Staff, Action = "Đổi", CreatedAt = now };
                    return councils.RunExclusiveAsync(async ct =>
                    {
                        var outcome = cancels
                            ? await councils.CancelAsync(w.CouncilId, w.Staff, now, "Hủy", log, [], [], ct)
                            : await councils.UpdateAsync(new CouncilChange(w.CouncilId, 1, "HĐ đổi", w.C, w.E, new DateOnly(2026, 12, 20), "B1",
                                [new CouncilSlotPlan(w.TopicId, 1, new TimeOnly(8, 0), new TimeOnly(8, 45))], now, log, [], []), true, ct);
                        return (outcome == CouncilWriteOutcome.Done, outcome);
                    });
                });
            });
            gate.SetResult();
            var (saved, changed) = (await save, await change);

            var council = await Query(db => db.DefenseCouncils.AsNoTracking().SingleAsync(c => c.Id == w.CouncilId));
            var sheets = await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == w.TopicId));
            if (saved.Status == TopicResultStatus.Ok)
            {
                Assert.Equal(CouncilWriteOutcome.Scored, changed);
                Assert.Equal((CouncilStatus.Published, w.D, 1), (council.Status, council.SecretaryId, sheets));
            }
            else
            {
                Assert.Equal(CouncilWriteOutcome.Done, changed);
                Assert.Null(council.FirstScoredAt);
                Assert.Equal(0, sheets);
            }
        }
    }

    [PostgresFact]
    public async Task TwoLecturersCreatingTheSameSheetKeepOnlyOne()
    {
        for (var i = 0; i < Rounds; i++)
        {
            var w = await Seed();
            var gate = new TaskCompletionSource();
            var tasks = new[] { 6m, 9m }.Select(score => Task.Run(async () =>
            {
                await gate.Task;
                return await Save(w, w.D, w.S1, ScoreRole.Chair, score);
            })).ToList();
            gate.SetResult();
            var results = await Task.WhenAll(tasks);

            Assert.Single(results, r => r.Status == TopicResultStatus.Ok);
            Assert.Single(results, r => r.Status == TopicResultStatus.Conflict);
            Assert.Equal(1, await Query(db => db.ScoreSheets.CountAsync(s => s.TopicId == w.TopicId)));
            Assert.Equal(1, await Query(db => db.ScoreSheetLogs
                .CountAsync(l => db.ScoreSheets.Any(s => s.Id == l.SheetId && s.TopicId == w.TopicId))));
            Assert.NotNull(await Query(db => db.DefenseCouncils.Where(c => c.Id == w.CouncilId).Select(c => c.FirstScoredAt).SingleAsync()));
        }
    }

    [PostgresFact]
    public async Task FirstSheetAndTemplateSwapLeaveSheetsOnTheAssignedTemplate()
    {
        for (var i = 0; i < Rounds; i++)
        {
            var w = await Seed();
            var replacement = await Query(async db =>
            {
                var template = ScoreSeed.NewTemplate($"Mẫu thay {Guid.NewGuid():N}");
                db.EvaluationTemplates.Add(template);
                await db.SaveChangesAsync();
                return template.Id;
            });
            var gate = new TaskCompletionSource();
            var save = Task.Run(async () => { await gate.Task; return await Save(w, w.A, w.S1, ScoreRole.Supervisor, 8m); });
            var swap = Task.Run(async () => { await gate.Task; return await Send(new AssignEvaluationTemplateCommand(w.RoundKey, "Supervisor", replacement)); });
            gate.SetResult();
            var (saved, swapped) = (await save, await swap);

            // Không bao giờ cả hai cùng thành công, và phiếu luôn dùng đúng mẫu đang gán.
            Assert.False(saved.Status == TopicResultStatus.Ok && swapped.Status == EvaluationResultStatus.Ok);
            var assigned = await Query(db => db.EvaluationTemplateAssignments
                .Where(a => a.RoundId == w.RoundKey && a.Role == GradingRole.Supervisor).Select(a => a.TemplateId).SingleAsync());
            var used = await Query(db => db.ScoreSheets.Where(s => s.TopicId == w.TopicId).Select(s => s.TemplateId).ToListAsync());
            Assert.All(used, id => Assert.Equal(assigned, id));
        }
    }
}
