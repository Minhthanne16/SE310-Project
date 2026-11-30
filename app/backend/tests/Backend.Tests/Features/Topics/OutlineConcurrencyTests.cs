using System.Data.Common;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Topics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace Backend.Tests;

public sealed class OutlineConcurrencyTests
{
    [PostgresFact]
    public async Task ApprovalCannotOvertakeAnInFlightRevisionRequest()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable)!;
        var database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = database, Pooling = false }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options;
        try
        {
            await VerifyRequestWins(options, connection);
        }
        finally
        {
            var adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
            await using var admin = new NpgsqlConnection(adminConnection);
            await admin.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private static async Task VerifyRequestWins(DbContextOptions<ApplicationDbContext> options, string connection)
    {
        var now = new DateTime(2026, 9, 16, 3, 0, 0, DateTimeKind.Utc);
        Guid supervisor;
        Guid topicId;
        TopicSubmission submission;
        await using (var db = new ApplicationDbContext(options))
        {
            await db.Database.MigrateAsync();
            supervisor = await RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, "GVOUTLINE");
            var student = await RoundWorkflowTests.SeedUser(db, UserRole.Student, "SVOUTLINE");
            var round = new ThesisRound { Name = "Outline race", NormalizedName = "outline race", Program = "Văn bằng 1", PeriodLabel = "HK1" };
            var topic = new ThesisTopic
            {
                RoundId = round.Id, Number = 1, Title = "Topic", Description = "Description",
                Field = "CNPM", SupervisorId = supervisor, Status = TopicStatus.Registered
            };
            topicId = topic.Id;
            submission = new TopicSubmission
            {
                TopicId = topic.Id, Kind = SubmissionKind.Outline, VersionNo = 1,
                SubmittedById = student, FileName = "outline.pdf", ObjectKey = "test-outline", SizeBytes = 10
            };
            db.AddRange(round, topic, submission);
            await db.SaveChangesAsync();
        }

        var gate = new RevisionInsertGate();
        await using var requestDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>(options)
            .AddInterceptors(gate).Options);
        await using var approvalDb = new ApplicationDbContext(options);
        await approvalDb.Database.OpenConnectionAsync();
        var approvalPid = ((NpgsqlConnection)approvalDb.Database.GetDbConnection()).ProcessID;

        TopicHistoryEntry History(string action) => new()
        {
            TopicId = topicId, ActorUserId = supervisor, Category = TopicHistoryCategories.Submission, Action = action
        };
        var request = new OutlineRepository(requestDb).AddRequestAsync(new RevisionRequest
        {
            TopicId = topicId, CreatedById = supervisor, RaisedOnSubmissionId = submission.Id, Content = "Revise outline"
        }, History("Request revision"), []);

        Task<OutlineWriteOutcome>? approval = null;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(15));
            approval = new OutlineRepository(approvalDb).ApproveAsync(topicId, submission, supervisor, now, History("Approve"), []);
            await using var observer = new NpgsqlConnection(connection);
            await observer.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT cardinality(pg_blocking_pids(@pid)) > 0", observer);
            command.Parameters.AddWithValue("pid", approvalPid);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            while (!approval.IsCompleted && !(bool)(await command.ExecuteScalarAsync(timeout.Token))!)
                await Task.Delay(20, timeout.Token);
        }
        finally
        {
            gate.Release.TrySetResult();
            await request;
            if (approval is not null) await approval;
        }

        Assert.Equal(OutlineWriteOutcome.Done, await request);
        Assert.Equal(OutlineWriteOutcome.Stale, await approval!);
        await using var check = new ApplicationDbContext(options);
        Assert.Null((await check.ThesisTopics.SingleAsync(t => t.Id == topicId)).OutlineApprovedAt);
        Assert.Single(await check.RevisionRequests.Where(r => r.TopicId == topicId && r.ResolvedAt == null).ToListAsync());
        Assert.Single(await check.TopicHistoryEntries.Where(h => h.TopicId == topicId).ToListAsync());
    }

    private sealed class RevisionInsertGate : DbCommandInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO \"RevisionRequests\"", StringComparison.Ordinal))
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }
    }
}
