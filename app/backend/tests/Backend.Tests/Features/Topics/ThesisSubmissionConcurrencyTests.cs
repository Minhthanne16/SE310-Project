using System.Data.Common;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// Audit 29/11 (P04): job tự chốt đọc "bản mới nhất" rồi chốt; nếu một lần nộp đang giữ khóa đề tài thì
// lần chốt phải chờ và thấy bản mới, không chốt nhầm bản cũ.
public sealed class ThesisSubmissionConcurrencyTests
{
    [PostgresFact]
    public async Task AutoLockOfAnOlderVersionFailsWhenANewUploadCommitsFirst()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable)!;
        var database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = database, Pooling = false }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options;
        try
        {
            await Verify(options, connection);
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

    private static async Task Verify(DbContextOptions<ApplicationDbContext> options, string connection)
    {
        var now = new DateTime(2026, 9, 16, 3, 0, 0, DateTimeKind.Utc);
        Guid supervisor, student, topicId;
        TopicSubmission first;
        await using (var db = new ApplicationDbContext(options))
        {
            await db.Database.MigrateAsync();
            supervisor = await RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, "GVTHESIS");
            student = await RoundWorkflowTests.SeedUser(db, UserRole.Student, "SVTHESIS");
            var round = new ThesisRound { Name = "Thesis race", NormalizedName = "thesis race", Program = "Văn bằng 1", PeriodLabel = "HK1" };
            var topic = new ThesisTopic
            {
                RoundId = round.Id, Number = 1, Title = "Topic", Description = "Description",
                Field = "CNPM", SupervisorId = supervisor, Status = TopicStatus.Registered
            };
            topicId = topic.Id;
            first = new TopicSubmission
            {
                TopicId = topic.Id, Kind = SubmissionKind.Final, VersionNo = 1,
                SubmittedById = student, FileName = "v1.pdf", ObjectKey = "thesis-v1", SizeBytes = 10
            };
            db.AddRange(round, topic, first);
            await db.SaveChangesAsync();
        }

        TopicHistoryEntry History(string action) => new()
        {
            TopicId = topicId, ActorUserId = student, Category = TopicHistoryCategories.Submission, Action = action
        };

        var gate = new SubmissionInsertGate();
        await using var uploadDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>(options).AddInterceptors(gate).Options);
        await using var lockDb = new ApplicationDbContext(options);
        await lockDb.Database.OpenConnectionAsync();
        var lockPid = ((NpgsqlConnection)lockDb.Database.GetDbConnection()).ProcessID;

        var upload = new SubmissionRepository(uploadDb).AddReportAsync(new TopicSubmission
        {
            TopicId = topicId, Kind = SubmissionKind.Final, SubmittedById = student,
            FileName = "v2.pdf", ObjectKey = "thesis-v2", SizeBytes = 10
        }, History("Upload v2"));

        Task<bool>? locking = null;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(15));
            // Lần chốt tự động đã đọc v1 là mới nhất, nhưng v2 đang giữ khóa đề tài.
            locking = new SubmissionRepository(lockDb).LockThesisAsync(topicId, first.Id, null, now, History("Auto lock v1"));
            await using var observer = new NpgsqlConnection(connection);
            await observer.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT cardinality(pg_blocking_pids(@pid)) > 0", observer);
            command.Parameters.AddWithValue("pid", lockPid);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            while (!locking.IsCompleted && !(bool)(await command.ExecuteScalarAsync(timeout.Token))!)
                await Task.Delay(20, timeout.Token);
        }
        finally
        {
            gate.Release.TrySetResult();
            await upload;
            if (locking is not null) await locking;
        }

        Assert.False(await locking!);
        await using var check = new ApplicationDbContext(options);
        Assert.Null((await check.ThesisTopics.SingleAsync(t => t.Id == topicId)).FinalThesisSubmissionId);
        Assert.Equal(2, await check.TopicSubmissions.CountAsync(s => s.TopicId == topicId && s.Kind == SubmissionKind.Final));

        // Chạy lại với bản mới nhất thì chốt đúng v2, và chạy lặp không chốt thêm lần nữa.
        var v2 = await check.TopicSubmissions.Where(s => s.TopicId == topicId).OrderByDescending(s => s.VersionNo).FirstAsync();
        await using var retryDb = new ApplicationDbContext(options);
        var repo = new SubmissionRepository(retryDb);
        // Thành viên giữ bản cũ trên màn hình cũng không chốt được bản cũ (PDR-090).
        Assert.False(await repo.LockThesisAsync(topicId, first.Id, student, now, History("Manual lock v1")));
        Assert.True(await repo.LockThesisAsync(topicId, v2.Id, null, now, History("Auto lock v2")));
        Assert.False(await repo.LockThesisAsync(topicId, v2.Id, null, now, History("Auto lock again")));
        await using var final = new ApplicationDbContext(options);
        Assert.Equal(v2.Id, (await final.ThesisTopics.SingleAsync(t => t.Id == topicId)).FinalThesisSubmissionId);
        Assert.Single(await final.TopicHistoryEntries.Where(h => h.TopicId == topicId && h.Action.StartsWith("Auto lock")).ToListAsync());
    }

    private sealed class SubmissionInsertGate : DbCommandInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO \"TopicSubmissions\"", StringComparison.Ordinal))
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }
    }
}
