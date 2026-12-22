using System.Data.Common;
using Backend.Application;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

public sealed class ProposalConcurrencyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReassignedProposalRejectsInFlightOldSupervisorDecision(bool reject)
    {
        var connection = $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False";
        await using var keeper = new SqliteConnection(connection);
        await keeper.OpenAsync();
        await VerifyRace(reject, options => options.UseSqlite(connection), postgres: false);
    }

    [PostgresFact]
    public Task ReassignmentWinsAgainstOldSupervisorAcceptOnPostgres() => VerifyPostgres(false);

    [PostgresFact]
    public Task ReassignmentWinsAgainstOldSupervisorRejectOnPostgres() => VerifyPostgres(true);

    private static async Task VerifyPostgres(bool reject)
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        var database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        var connection = new NpgsqlConnectionStringBuilder(server!) { Database = database, Pooling = false }.ConnectionString;
        try
        {
            await VerifyRace(reject, options => options.UseNpgsql(connection), postgres: true);
        }
        finally
        {
            var adminConnection = new NpgsqlConnectionStringBuilder(server!) { Database = "postgres", Pooling = false }.ConnectionString;
            await using var admin = new NpgsqlConnection(adminConnection);
            await admin.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private static async Task VerifyRace(bool reject, Action<DbContextOptionsBuilder> configure, bool postgres)
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 9, 8, 3, 0, 0, TimeSpan.Zero));
        var gate = new DecisionGate();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            configure(options);
            options.AddInterceptors(gate);
        });
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        await using var provider = services.BuildServiceProvider();

        Guid student, oldSupervisor, newSupervisor, roundId;
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (postgres) await db.Database.MigrateAsync();
            else await db.Database.EnsureCreatedAsync();

            student = await RoundWorkflowTests.SeedUser(db, UserRole.Student, "SVRACE", unit: "KTPM2023");
            oldSupervisor = await RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, "GVOLD", unit: "CNPM");
            newSupervisor = await RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, "GVNEW", unit: "CNPM");
            var round = new ThesisRound
            {
                Name = "Proposal race", NormalizedName = "proposal race", Program = "Văn bằng 1", PeriodLabel = "HK1",
                Status = RoundStatus.Running, OpenedAt = clock.GetUtcNow().UtcDateTime,
                TopicsPublishedAt = clock.GetUtcNow().UtcDateTime
            };
            round.Milestones.Add(new RoundMilestone
            {
                RoundId = round.Id, Key = MilestoneKey.TopicRegistration,
                StartDate = new DateOnly(2026, 9, 8), EndDate = new DateOnly(2026, 9, 13)
            });
            round.Participants.AddRange([
                new RoundParticipant { RoundId = round.Id, UserId = student, Kind = ParticipantKind.Student },
                new RoundParticipant { RoundId = round.Id, UserId = oldSupervisor, Kind = ParticipantKind.Lecturer },
                new RoundParticipant { RoundId = round.Id, UserId = newSupervisor, Kind = ParticipantKind.Lecturer }
            ]);
            db.ThesisRounds.Add(round);
            await db.SaveChangesAsync();
            roundId = round.Id;
        }

        async Task<T> Send<T>(IRequest<T> request)
        {
            using var scope = provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
        }

        var created = await Send(new CreateProposalCommand(student, new ProposalInputDto
        {
            RoundId = roundId, SupervisorId = oldSupervisor, Title = "Original", Field = "CNPM", Description = "Original description"
        }));
        Assert.Equal(TopicResultStatus.Created, created.Status);
        var proposalId = created.Response.Data!.Id;
        IRequest<TopicResult<TopicDto>> Decision(Guid lecturer) => reject
            ? new RejectProposalCommand(lecturer, proposalId, "Duplicate topic")
            : new AcceptProposalCommand(lecturer, proposalId);

        gate.Arm();
        var oldDecision = Send(Decision(oldSupervisor));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(15));
            var edited = await Send(new UpdateProposalCommand(student, proposalId, new ProposalUpdateDto
            {
                SupervisorId = newSupervisor, Title = "Edited", Field = "CNPM", Description = "Edited description"
            }));
            Assert.Equal(TopicResultStatus.Ok, edited.Status);
        }
        finally
        {
            gate.Release.TrySetResult();
            await oldDecision;
        }

        Assert.Equal(TopicResultStatus.Conflict, (await oldDecision).Status);
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var persisted = await db.ThesisTopics.Include(t => t.History).SingleAsync(t => t.Id == proposalId);
            Assert.Equal(newSupervisor, persisted.SupervisorId);
            Assert.Equal("Edited", persisted.Title);
            Assert.Equal(TopicStatus.PendingApproval, persisted.Status);
            Assert.Equal(2, persisted.History.Count);
            Assert.All(persisted.History, h => Assert.Equal(student, h.ActorUserId));
        }

        // PDR-092: GV bị bỏ khỏi danh sách mời còn lời mời đã hủy nên nhận 409, không phải 403.
        Assert.Equal(TopicResultStatus.Conflict, (await Send(Decision(oldSupervisor))).Status);
        Assert.Equal(TopicResultStatus.Ok, (await Send(Decision(newSupervisor))).Status);
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var persisted = await db.ThesisTopics.Include(t => t.History).SingleAsync(t => t.Id == proposalId);
            Assert.Equal(reject ? TopicStatus.Rejected : TopicStatus.Registered, persisted.Status);
            Assert.Equal(3, persisted.History.Count);
            Assert.Single(persisted.History, h => h.ActorUserId == newSupervisor);
        }
    }

    // Pause after the handler's authorization read, before the repository starts its write transaction.
    private sealed class DecisionGate : DbTransactionInterceptor
    {
        private int _armed;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Arm() => Interlocked.Exchange(ref _armed, 1);

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _armed, 0) == 1)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }
    }
}
