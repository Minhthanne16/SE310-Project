using Backend.Application;
using Backend.Application.Evaluations;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

public sealed class EvaluationAssignmentConcurrencyTests
{
    [Fact]
    public void PostgreSqlModelMatchesMigrationSnapshot()
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_evaluation_model_check").Options);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [PostgresFact]
    public async Task ConcurrentAssignmentsAndUnassignmentSerializeByRoundAndRole()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable)!;
        var database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = database, Pooling = false }.ConnectionString;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(connection));
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        await using var provider = services.BuildServiceProvider();

        async Task<T> Send<T>(IRequest<T> request)
        {
            using var scope = provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
        }

        async Task AssertIntervals(int expected)
        {
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var current = await db.EvaluationTemplateAssignments.SingleOrDefaultAsync(a => a.RoundId == EvaluationTemplateWorkflowTests.R1);
            var history = await db.EvaluationTemplateAssignmentHistory.Where(h => h.RoundId == EvaluationTemplateWorkflowTests.R1).OrderBy(h => h.CreatedAt).ToListAsync();
            Assert.Equal(expected, history.Count);
            var active = history.Where(h => h.EndedAt == null && !h.IsLegacyUncertain).ToList();
            if (current is null) Assert.Empty(active);
            else Assert.Equal(current.TemplateId, Assert.Single(active).TemplateId);
            Assert.All(history.Where(h => h.EndedAt.HasValue), h => Assert.True(h.EndedAt >= h.CreatedAt));
        }

        try
        {
            using (var scope = provider.CreateScope())
                await VerifyLegacyMigrationAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
            using (var scope = provider.CreateScope())
                await EvaluationTemplateWorkflowTests.SeedRounds(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
            var first = (await Send(new CreateEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.CommitteeTemplate("First")))).Response.Data!;
            var second = (await Send(new CreateEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.CommitteeTemplate("Second")))).Response.Data!;
            var commands = new[]
            {
                new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", first.Id),
                new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", second.Id)
            };
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = commands.Select(async command => { await gate.Task; return await Send(command); }).ToArray();
            gate.SetResult();
            Assert.All(await Task.WhenAll(tasks), result => Assert.Equal(EvaluationResultStatus.Ok, result.Status));
            await AssertIntervals(2);

            var current = Assert.Single((await Send(new GetEvaluationAssignmentsQuery(EvaluationTemplateWorkflowTests.R1))).Data!);
            var repeat = new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", current.TemplateId);
            Assert.All(await Task.WhenAll(Send(repeat), Send(repeat)), result => Assert.Equal(EvaluationResultStatus.Ok, result.Status));
            await AssertIntervals(2);

            var replacement = current.TemplateId == first.Id ? commands[1] : commands[0];
            var assignTask = Send(replacement);
            var unassignTask = Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee"));
            await Task.WhenAll(assignTask, unassignTask);
            Assert.Equal(EvaluationResultStatus.Ok, (await assignTask).Status);
            Assert.Equal(EvaluationResultStatus.Ok, (await unassignTask).Status);
            await AssertIntervals(3);

            // Gán chạy đua với đóng và sửa mẫu chưa khóa: bên nào trước cũng được, nhưng không phá bất biến.
            for (var i = 0; i < 5; i++)
            {
                var closing = (await Send(new CreateEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.CommitteeTemplate($"Close {i}")))).Response.Data!;
                var assignClosing = Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Committee", closing.Id));
                var close = Send(new ChangeEvaluationTemplateStatusCommand(closing.Id, "Closed"));
                await Task.WhenAll(assignClosing, close);
                Assert.Equal(EvaluationResultStatus.Ok, (await close).Status);
                var closedNow = (await Send(new GetEvaluationTemplateQuery(closing.Id))).Response.Data!;
                // Gán thành công thì phải để lại đúng một lịch sử và khóa phiên bản; bị từ chối thì không để lại gì.
                var assignedClosing = (await assignClosing).Status == EvaluationResultStatus.Ok;
                Assert.Equal(assignedClosing ? 1 : 0, closedNow.AssignmentHistory.Count);
                Assert.Equal(assignedClosing, closedNow.IsVersionLocked);

                var editing = (await Send(new CreateEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.CommitteeTemplate($"Edit {i}")))).Response.Data!;
                var assignEditing = Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb2, "Committee", editing.Id));
                var edit = Send(new UpdateEvaluationTemplateCommand(editing.Id, EvaluationTemplateWorkflowTests.CommitteeTemplate($"Edit {i}", "Draft")));
                await Task.WhenAll(assignEditing, edit);
                var editedNow = (await Send(new GetEvaluationTemplateQuery(editing.Id))).Response.Data!;
                // Không bao giờ có chuyện mẫu đã gán mà bị sửa về Nháp.
                Assert.NotEqual((await assignEditing).Status == EvaluationResultStatus.Ok, (await edit).Status == EvaluationResultStatus.Ok);
                Assert.Equal(editedNow.IsVersionLocked ? "Active" : "Draft", editedNow.Status);
            }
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
    private static async Task VerifyLegacyMigrationAsync(ApplicationDbContext db)
    {
        await db.Database.GetService<IMigrator>().MigrateAsync("20261129051430_PreserveEvaluationTemplateVersions");
        var currentId = Guid.NewGuid();
        var oldId = Guid.NewGuid();
        var noHistoryId = Guid.NewGuid();
        var assignmentId = Guid.NewGuid();
        var latestId = Guid.NewGuid();
        var earlierId = Guid.NewGuid();
        var orphanId = Guid.NewGuid();
        var start = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var later = start.AddDays(1);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "EvaluationTemplates" ("Id", "Name", "NormalizedName", "MaxScore", "Status", "CreatedAt", "IsVersionLocked")
            VALUES ({currentId}, 'Legacy current', 'LEGACY CURRENT', 10, 'Active', {start}, TRUE),
                   ({oldId}, 'Legacy previous', 'LEGACY PREVIOUS', 10, 'Active', {start}, TRUE),
                   ({noHistoryId}, 'Legacy unknown', 'LEGACY UNKNOWN', 10, 'Draft', {start}, TRUE)
            """);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "EvaluationTemplateAssignments" ("Id", "RoundId", "Role", "TemplateId", "CreatedAt")
            VALUES ({assignmentId}, 'legacy-round', 'Committee', {currentId}, {start})
            """);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "EvaluationTemplateAssignmentHistory" ("Id", "RoundId", "Role", "TemplateId", "CreatedAt")
            VALUES ({orphanId}, 'legacy-round', 'Committee', {oldId}, {start}),
                   ({earlierId}, 'legacy-round', 'Committee', {currentId}, {start}),
                   ({latestId}, 'legacy-round', 'Committee', {currentId}, {later})
            """);

        await db.Database.MigrateAsync();

        var history = await db.EvaluationTemplateAssignmentHistory.AsNoTracking().ToListAsync();
        Assert.Equal(3, history.Count);
        Assert.Equal(latestId, Assert.Single(history, h => !h.IsLegacyUncertain).Id);
        Assert.All(history, h => Assert.Null(h.EndedAt));
        Assert.Equal(3, await db.EvaluationTemplates.CountAsync(t => t.IsVersionLocked));
        Assert.True((await db.EvaluationTemplates.SingleAsync(t => t.Id == noHistoryId)).IsVersionLocked);
    }
}
