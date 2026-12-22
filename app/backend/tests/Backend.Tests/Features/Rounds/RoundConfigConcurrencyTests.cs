using Backend.Application;
using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Rounds;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// A10 (QA-12): kiểm chứng khóa nguyên tử giữa mở đợt và lưu cấu hình điểm / maxGroupSize / mặc định chương trình trên PostgreSQL.
public sealed class RoundConfigConcurrencyTests : IAsyncLifetime
{
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 9, 1, 3, 0, 0, TimeSpan.Zero));
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return;

        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        var testConnection = new NpgsqlConnectionStringBuilder(server) { Database = _database, MaxPoolSize = 30 }.ConnectionString;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(testConnection));
        services.AddScoped<IRoundRepository, RoundRepository>();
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

    private async Task<TResponse> Send<TResponse>(IRequest<TResponse> request)
    {
        using var scope = _provider!.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task<Guid> CreateReadyDraftRoundAsync(string name, string program)
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = name,
            Program = program,
            PeriodLabel = "HK1 2026-2027"
        }));
        Assert.Equal(RoundResultStatus.Created, created.Status);
        var id = created.Response.Data!.Id;

        var milestones = await Send(new UpdateRoundMilestonesCommand(id, new RoundMilestonesInputDto
        {
            Milestones = RoundRules.OrderedKeys.Select((key, idx) => new RoundMilestoneInputDto
            {
                Key = RoundRules.KeyName(key),
                StartDate = idx switch { 0 => "2026-09-01", 1 => "2026-09-08", 2 => "2026-09-15", _ => null },
                EndDate = idx switch { 0 => "2026-09-07", 1 => "2026-09-14", 2 => "2026-09-25", _ => null },
                AllowLate = ThesisRound.HasLateToggle(key) ? false : null,
                NotifyAudience = "Tất cả"
            }).ToList()
        }));
        Assert.Equal(RoundResultStatus.Ok, milestones.Status);
        return id;
    }

    [PostgresFact]
    public async Task GradingSaveReadingDraftBeforeOpenCannotOverwriteAfterRoundOpens()
    {
        var program = "Văn bằng 1";
        var roundId = await CreateReadyDraftRoundAsync("Đợt barrier điểm", program);
        var readDraftSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var openedSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Giả lập đúng cửa sổ race: request lưu điểm đọc được Draft, sau đó dừng ở barrier cho tới khi OpenRound commit Running.
        var gradingTask = Task.Run(async () =>
        {
            using var scope = _provider!.CreateScope();
            var innerRepo = scope.ServiceProvider.GetRequiredService<IRoundRepository>();
            var barrierRepo = new BarrierRoundRepository(innerRepo, readDraftSignal, openedSignal);
            var handler = new UpdateRoundGradingHandler(barrierRepo, _clock);
            return await handler.Handle(new UpdateRoundGradingCommand(roundId, new UpdateRoundGradingDto
            {
                WeightChair = 0m,
                WeightSecretary = 2m,
                WeightSupervisor = 3m,
                WeightReviewer = 5m,
                DeviationThreshold = 1.5m,
                SaveAsProgramDefault = true
            }), CancellationToken.None);
        });

        await readDraftSignal.Task;
        var openResult = await Send(new OpenRoundCommand(roundId));
        Assert.Equal(RoundResultStatus.Ok, openResult.Status);
        openedSignal.SetResult();

        var gradingResult = await gradingTask;
        Assert.Equal(RoundResultStatus.Conflict, gradingResult.Status);

        // Kiểm trực tiếp DB: đợt đã Running, hệ số vẫn mặc định (1,1,2,2) và KHÔNG tạo ProgramRoundDefaults.
        using var verifyScope = _provider!.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await db.ThesisRounds.AsNoTracking().SingleAsync(r => r.Id == roundId);
        Assert.Equal(RoundStatus.Running, persisted.Status);
        Assert.Equal(1m, persisted.GradingConfig.WeightChair);
        Assert.Equal(1m, persisted.GradingConfig.WeightSecretary);
        Assert.Equal(2m, persisted.GradingConfig.WeightSupervisor);
        Assert.Equal(2m, persisted.GradingConfig.WeightReviewer);
        Assert.False(await db.ProgramRoundDefaults.AsNoTracking().AnyAsync(d => d.Program == program));
    }

    [PostgresFact]
    public async Task MaxGroupSizeSaveReadingDraftBeforeOpenCannotOverwriteAfterRoundOpens()
    {
        var program = "Văn bằng 2";
        var roundId = await CreateReadyDraftRoundAsync("Đợt barrier nhóm", program);
        var readDraftSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var openedSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var updateTask = Task.Run(async () =>
        {
            using var scope = _provider!.CreateScope();
            var innerRepo = scope.ServiceProvider.GetRequiredService<IRoundRepository>();
            var barrierRepo = new BarrierRoundRepository(innerRepo, readDraftSignal, openedSignal);
            var handler = new UpdateRoundHandler(barrierRepo, _clock);
            return await handler.Handle(new UpdateRoundCommand(roundId, new RoundInfoDto
            {
                Name = "Đợt barrier nhóm",
                Program = program,
                PeriodLabel = "HK1 2026-2027",
                MaxGroupSize = 1,
                SaveGroupSizeAsProgramDefault = true
            }), CancellationToken.None);
        });

        await readDraftSignal.Task;
        var openResult = await Send(new OpenRoundCommand(roundId));
        Assert.Equal(RoundResultStatus.Ok, openResult.Status);
        openedSignal.SetResult();

        var updateResult = await updateTask;
        Assert.Equal(RoundResultStatus.Conflict, updateResult.Status);

        using var verifyScope = _provider!.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await db.ThesisRounds.AsNoTracking().SingleAsync(r => r.Id == roundId);
        Assert.Equal(RoundStatus.Running, persisted.Status);
        Assert.Equal(2, persisted.MaxGroupSize);
        Assert.False(await db.ProgramRoundDefaults.AsNoTracking().AnyAsync(d => d.Program == program));
    }

    [PostgresFact]
    public async Task ParallelOpenAndConfigSavePreservesAtomicConsistencyInDatabase()
    {
        var program = "Thạc sĩ";
        var roundId = await CreateReadyDraftRoundAsync("Đợt race song song", program);
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var openTask = Task.Run(async () =>
        {
            await startGate.Task;
            return await Send(new OpenRoundCommand(roundId));
        });
        var gradingTask = Task.Run(async () =>
        {
            await startGate.Task;
            return await Send(new UpdateRoundGradingCommand(roundId, new UpdateRoundGradingDto
            {
                WeightChair = 0m,
                WeightSecretary = 1m,
                WeightSupervisor = 2m,
                WeightReviewer = 2m,
                DeviationThreshold = 1.5m,
                SaveAsProgramDefault = true
            }));
        });

        startGate.SetResult();
        var openResult = await openTask;
        var gradingResult = await gradingTask;

        Assert.Equal(RoundResultStatus.Ok, openResult.Status);
        Assert.Contains(gradingResult.Status, new[] { RoundResultStatus.Ok, RoundResultStatus.Conflict });

        using var verifyScope = _provider!.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await db.ThesisRounds.AsNoTracking().SingleAsync(r => r.Id == roundId);
        var defaults = await db.ProgramRoundDefaults.AsNoTracking().SingleOrDefaultAsync(d => d.Program == program);
        Assert.Equal(RoundStatus.Running, persisted.Status);

        if (gradingResult.Status == RoundResultStatus.Ok)
        {
            Assert.Equal(0m, persisted.GradingConfig.WeightChair);
            Assert.NotNull(defaults);
            Assert.Equal(0m, defaults!.WeightChair);
        }
        else
        {
            Assert.Equal(1m, persisted.GradingConfig.WeightChair);
            Assert.Null(defaults);
        }
    }

    [PostgresFact]
    public Task GradingConfigCommittedBeforeOpenIsPreservedWithProgramDefaults() => ConfigBeforeOpenAsync(grading: true);

    [PostgresFact]
    public Task MaxGroupSizeCommittedBeforeOpenIsPreservedWithProgramDefaults() => ConfigBeforeOpenAsync(grading: false);

    private async Task ConfigBeforeOpenAsync(bool grading)
    {
        const string program = "Văn bằng 1";
        const string name = "Đợt config trước open";
        var id = await CreateReadyDraftRoundAsync(name, program);
        using (var seedScope = _provider!.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.ProgramRoundDefaults.Add(new ProgramRoundDefaults
            {
                Program = program, MaxGroupSize = 2,
                WeightChair = 4m, WeightSecretary = 3m, WeightSupervisor = 2m, WeightReviewer = 1m
            });
            await db.SaveChangesAsync();
        }

        var configStaged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var openReadDraft = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ready.SetResult();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = timeout.Token;

        var configTask = Task.Run(async () =>
        {
            using var scope = _provider!.CreateScope();
            var repository = new BarrierRoundRepository(scope.ServiceProvider.GetRequiredService<IRoundRepository>(),
                new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), ready,
                async () =>
                {
                    // The real config transaction holds the PostgreSQL lock until Open has read the old Draft.
                    configStaged.SetResult();
                    await openReadDraft.Task.WaitAsync(token);
                });
            return grading
                ? await new UpdateRoundGradingHandler(repository, _clock).Handle(new UpdateRoundGradingCommand(id, new UpdateRoundGradingDto
                {
                    WeightChair = 0m, WeightSecretary = 2m, WeightSupervisor = 3m, WeightReviewer = 5m,
                    DeviationThreshold = 1.5m, ExcellentMin = 9.5m, GoodMin = 8.5m, FairMin = 6.5m, AverageMin = 4m,
                    SaveAsProgramDefault = true
                }), token)
                : await new UpdateRoundHandler(repository, _clock).Handle(new UpdateRoundCommand(id, new RoundInfoDto
                {
                    Name = name, Program = program, PeriodLabel = "HK1 2026-2027",
                    MaxGroupSize = 1, SaveGroupSizeAsProgramDefault = true
                }), token);
        }, token);

        await configStaged.Task.WaitAsync(token);
        using var openScope = _provider!.CreateScope();
        var openRepository = new BarrierRoundRepository(openScope.ServiceProvider.GetRequiredService<IRoundRepository>(), openReadDraft, ready);
        var openTask = new OpenRoundHandler(openRepository, _clock).Handle(new OpenRoundCommand(id), token);
        var configResult = await configTask.WaitAsync(token);
        var openResult = await openTask.WaitAsync(token);
        Assert.Equal(RoundResultStatus.Ok, configResult.Status);
        Assert.Equal(RoundResultStatus.Ok, openResult.Status);

        using var verifyScope = _provider!.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await verifyDb.ThesisRounds.AsNoTracking().SingleAsync(r => r.Id == id);
        var defaults = await verifyDb.ProgramRoundDefaults.AsNoTracking().SingleAsync(d => d.Program == program);
        Assert.Equal(RoundStatus.Running, persisted.Status);
        if (grading)
        {
            Assert.Equal((0m, 2m, 3m, 5m, 1.5m, 9.5m, 8.5m, 6.5m, 4m),
                (persisted.GradingConfig.WeightChair, persisted.GradingConfig.WeightSecretary, persisted.GradingConfig.WeightSupervisor,
                 persisted.GradingConfig.WeightReviewer, persisted.GradingConfig.DeviationThreshold, persisted.GradingConfig.ExcellentMin,
                 persisted.GradingConfig.GoodMin, persisted.GradingConfig.FairMin, persisted.GradingConfig.AverageMin));
            Assert.Equal((0m, 2m, 3m, 5m, 1.5m, 9.5m, 8.5m, 6.5m, 4m),
                (defaults.WeightChair, defaults.WeightSecretary, defaults.WeightSupervisor, defaults.WeightReviewer,
                 defaults.DeviationThreshold, defaults.ExcellentMin, defaults.GoodMin, defaults.FairMin, defaults.AverageMin));
            Assert.Equal(2, persisted.MaxGroupSize);
            Assert.Equal(2, defaults.MaxGroupSize);
        }
        else
        {
            Assert.Equal(1, persisted.MaxGroupSize);
            Assert.Equal(1, defaults.MaxGroupSize);
            Assert.Equal((1m, 1m, 2m, 2m), (persisted.GradingConfig.WeightChair, persisted.GradingConfig.WeightSecretary,
                persisted.GradingConfig.WeightSupervisor, persisted.GradingConfig.WeightReviewer));
            Assert.Equal((4m, 3m, 2m, 1m), (defaults.WeightChair, defaults.WeightSecretary, defaults.WeightSupervisor, defaults.WeightReviewer));
        }
    }

    private sealed class BarrierRoundRepository(
        IRoundRepository inner,
        TaskCompletionSource afterGetById,
        TaskCompletionSource proceedBeforeSave,
        Func<Task>? afterStageDefaults = null) : IRoundRepository
    {
        public async Task<ThesisRound?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var round = await inner.GetByIdAsync(id, cancellationToken);
            afterGetById.TrySetResult();
            return round;
        }

        public async Task<bool> SaveDraftConfigAsync(ThesisRound round, Action<ThesisRound> apply,
            Func<Task>? stageDefaults = null, CancellationToken cancellationToken = default)
        {
            await proceedBeforeSave.Task;
            return await inner.SaveDraftConfigAsync(round, apply, async () =>
            {
                if (stageDefaults is not null) await stageDefaults();
                if (afterStageDefaults is not null) await afterStageDefaults();
            }, cancellationToken);
        }

        public Task<IReadOnlyList<ThesisRound>> ListAsync(RoundStatus? status, string? program, string? normalizedSearch, CancellationToken cancellationToken = default) => inner.ListAsync(status, program, normalizedSearch, cancellationToken);
        public Task<RoundMilestone?> GetMilestoneAsync(Guid roundId, MilestoneKey key, CancellationToken cancellationToken = default) => inner.GetMilestoneAsync(roundId, key, cancellationToken);
        public Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken = default) => inner.NameExistsAsync(normalizedName, exceptId, cancellationToken);
        public Task AddAsync(ThesisRound round, CancellationToken cancellationToken = default) => inner.AddAsync(round, cancellationToken);
        public Task SaveAsync(CancellationToken cancellationToken = default) => inner.SaveAsync(cancellationToken);
        public void AddNotifications(IEnumerable<Notification> notifications) => inner.AddNotifications(notifications);
        public void AuditMilestones(Guid roundId, Guid? actorId, DateTime now, string details) => inner.AuditMilestones(roundId, actorId, now, details);
        public void AuditRegistrationExtended(Guid roundId, Guid? actorId, DateTime now, string details) => inner.AuditRegistrationExtended(roundId, actorId, now, details);
        public Task StageCouncilDateShiftAsync(Guid roundId, int days, CancellationToken cancellationToken = default) => inner.StageCouncilDateShiftAsync(roundId, days, cancellationToken);
        public Task AuditExportAsync(Guid roundId, Guid actorId, DateTime now, string sections, CancellationToken cancellationToken = default) => inner.AuditExportAsync(roundId, actorId, now, sections, cancellationToken);
        public Task<OpenRoundOutcome> OpenAsync(ThesisRound round, DateTime now, Guid? actorId, Func<IReadOnlyList<RoundParticipant>, IReadOnlyList<Notification>> notifications, CancellationToken cancellationToken = default) => inner.OpenAsync(round, now, actorId, notifications, cancellationToken);
        public Task<PublishTopicsOutcome> PublishTopicsAsync(Guid roundId, Guid? actorId, DateTime now, Func<ThesisRound, bool> inWindow, CancellationToken cancellationToken = default) => inner.PublishTopicsAsync(roundId, actorId, now, inWindow, cancellationToken);
        public Task<FinishRoundOutcome> FinishAsync(Guid roundId, DateTime now, Guid? actorId, Func<ThesisRound, IReadOnlyList<string>> pendingTopics, CancellationToken cancellationToken = default) => inner.FinishAsync(roundId, now, actorId, pendingTopics, cancellationToken);
        public Task DeleteAsync(ThesisRound round, DateTime now, CancellationToken cancellationToken = default) => inner.DeleteAsync(round, now, cancellationToken);
        public Task<AddParticipantsOutcome> AddParticipantsAsync(IReadOnlyList<RoundParticipant> participants, Guid? actorId, DateTime now, CancellationToken cancellationToken = default) => inner.AddParticipantsAsync(participants, actorId, now, cancellationToken);
        public Task<string?> RemoveParticipantAsync(RoundParticipant participant, Guid? actorId, DateTime now, CancellationToken cancellationToken = default) => inner.RemoveParticipantAsync(participant, actorId, now, cancellationToken);
        public Task<Dictionary<Guid, string>> GetRemovalBlockersAsync(Guid roundId, IReadOnlyCollection<RoundParticipant> participants, CancellationToken cancellationToken = default) => inner.GetRemovalBlockersAsync(roundId, participants, cancellationToken);
        public Task<IReadOnlyList<User>> GetActiveUsersAsync(UserRole role, CancellationToken cancellationToken = default) => inner.GetActiveUsersAsync(role, cancellationToken);
        public Task<IReadOnlyList<User>> GetActiveUsersByCodesOrEmailsAsync(UserRole role, IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default) => inner.GetActiveUsersByCodesOrEmailsAsync(role, codes, cancellationToken);
        public Task<IReadOnlyList<RoundConflict>> FindRunningRoundConflictsAsync(Guid exceptRoundId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default) => inner.FindRunningRoundConflictsAsync(exceptRoundId, studentIds, cancellationToken);
        public Task<ProgramRoundDefaults?> GetProgramDefaultsAsync(string program, CancellationToken cancellationToken = default) => inner.GetProgramDefaultsAsync(program, cancellationToken);
        public Task StageProgramGroupSizeAsync(string program, int maxGroupSize, Guid? actorId, DateTime now, CancellationToken cancellationToken = default) => inner.StageProgramGroupSizeAsync(program, maxGroupSize, actorId, now, cancellationToken);
        public Task StageProgramGradingDefaultsAsync(ProgramRoundDefaults defaults, CancellationToken cancellationToken = default) => inner.StageProgramGradingDefaultsAsync(defaults, cancellationToken);
        public Task SaveProgramDefaultsAsync(ProgramRoundDefaults defaults, CancellationToken cancellationToken = default) => inner.SaveProgramDefaultsAsync(defaults, cancellationToken);
        public Task<LecturerRoleBlockers> GetLecturerRoleBlockersAsync(Guid roundId, CancellationToken cancellationToken = default) => inner.GetLecturerRoleBlockersAsync(roundId, cancellationToken);
        public Task<string?> UpdateLecturerRolesAsync(Guid roundId, Guid userId, bool isSupervisor, bool isReviewer, bool isCommittee, DateTime now, Guid? actorId, CancellationToken cancellationToken = default) => inner.UpdateLecturerRolesAsync(roundId, userId, isSupervisor, isReviewer, isCommittee, now, actorId, cancellationToken);
        public Task SaveLecturerRolesBatchAsync(Guid roundId, IReadOnlyList<(Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee)> updates, IReadOnlyList<(Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee)> adds, DateTime now, Guid? actorId, CancellationToken cancellationToken = default) => inner.SaveLecturerRolesBatchAsync(roundId, updates, adds, now, actorId, cancellationToken);
    }
}
