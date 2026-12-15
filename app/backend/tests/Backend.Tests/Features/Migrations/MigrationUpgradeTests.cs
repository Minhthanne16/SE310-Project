using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// D09 — nâng cấp database đã có dữ liệu nghiệp vụ lên migration mới nhất trên PostgreSQL thật: mọi dòng của các bảng
// sẵn có giữ nguyên từng giá trị; chỉ bảng mẫu Products bị bỏ (PDR-080). Chỉ chạy khi đặt QLKLTN_TEST_POSTGRES.
public sealed class MigrationUpgradeTests : IAsyncLifetime
{
    // Mốc trước TopicSeenMarkers, TopicReservations, RemoveProducts, EvaluationTemplateStatusHistory. Bốn migration này
    // chỉ thêm hoặc bỏ bảng nên model hiện tại ghi được dữ liệu vào schema cũ; thêm migration đổi cột thì phải
    // chuyển phần ghi dữ liệu sang SQL.
    private const string From = "20261201141410_AddMilestoneReminders";

    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private string _connection = string.Empty;

    public Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return Task.CompletedTask;
        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        _connection = new NpgsqlConnectionStringBuilder(server) { Database = _database, Pooling = false }.ConnectionString;
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_database.Length == 0) return;
        await using var admin = new NpgsqlConnection(_adminConnection);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    private ApplicationDbContext Context() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(_connection).Options);

    private async Task<List<string>> Query(string sql)
    {
        await using var connection = new NpgsqlConnection(_connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
        return rows;
    }

    private Task<List<string>> Tables() => Query(
        "SELECT table_name::text FROM information_schema.tables WHERE table_schema = 'public' " +
        "AND table_name <> '__EFMigrationsHistory' ORDER BY 1");

    private Task<List<string>> Columns(string table) => Query(
        $"SELECT column_name::text FROM information_schema.columns WHERE table_schema = 'public' AND table_name = '{table}' ORDER BY ordinal_position");

    // Toàn bộ giá trị các cột sẵn có của một bảng, không phụ thuộc thứ tự đọc.
    private async Task<string> Fingerprint(string table, IReadOnlyList<string> columns)
    {
        var rowExpr = string.Join(", ", columns.Select(c => $"t.\"{c}\""));
        return (await Query(
            $"SELECT count(*) || ':' || md5(coalesce(string_agg(row({rowExpr})::text, '|' ORDER BY row({rowExpr})::text), '')) FROM \"{table}\" t")).Single();
    }

    [PostgresFact]
    public async Task UpgradingADatabaseWithDomainDataKeepsEveryExistingRow()
    {
        await using (var old = Context())
        {
            await old.GetService<IMigrator>().MigrateAsync(From);
            var world = await ScoreWorkflowTests.SeedWorld(old);
            var topic = await ScoreWorkflowTests.SeedTopic(old, world, 2, seedSlot: false);
            await old.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "DefenseSlots" ("Id", "CouncilId", "TopicId", "Order", "StartTime", "EndTime", "Status", "CreatedAt")
                VALUES ({Guid.NewGuid()}, {world.CouncilId}, {topic.Id}, {1}, {new TimeOnly(8, 0)}, {new TimeOnly(8, 45)}, {"Active"}, {new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)})
                """);
            foreach (var student in topic.Students)
                old.ScoreSheets.Add(new ScoreSheet
                {
                    TopicId = topic.Id, StudentId = student, Role = ScoreRole.Supervisor, GraderId = world.A,
                    EnteredById = world.A, TemplateId = world.TemplateId, Total = 8.25m, MaxScore = 10, Score = 8.25m
                });
            await old.SaveChangesAsync();
            await old.Database.ExecuteSqlRawAsync(
                "INSERT INTO \"Products\" (\"Id\", \"CreatedAt\", \"Description\", \"IsActive\", \"Name\", \"Price\", \"Stock\") " +
                "VALUES (gen_random_uuid(), now(), 'mẫu', true, 'mẫu', 1, 1)");
        }

        var oldColumns = new Dictionary<string, List<string>>();
        var before = new Dictionary<string, string>();
        foreach (var table in await Tables())
        {
            var cols = await Columns(table);
            oldColumns[table] = cols;
            before[table] = await Fingerprint(table, cols);
        }
        foreach (var table in new[] { "Users", "ThesisRounds", "ThesisGroups", "ThesisTopics", "TopicSubmissions",
                     "DefenseSlots", "ScoreSheets", "EvaluationTemplates", "EvaluationTemplateAssignments" })
            Assert.False(before[table].StartsWith("0:"), $"{table} chưa có dữ liệu để kiểm.");

        await using (var upgrade = Context())
        {
            await upgrade.Database.MigrateAsync();
            // Chạy lại không đổi gì.
            await upgrade.Database.MigrateAsync();
            Assert.Empty(await upgrade.Database.GetPendingMigrationsAsync());
            // Ứng dụng đọc được dữ liệu cũ bằng model mới, kể cả trạng thái công bố lượt được backfill (PDR-084).
            Assert.Equal(2, await upgrade.ScoreSheets.CountAsync(s => s.Score == 8.25m));
            var slot = await upgrade.DefenseSlots.SingleAsync();
            Assert.Equal(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), slot.PublishedAt);
        }

        var after = await Tables();
        Assert.Equal(["Products"], before.Keys.Except(after));
        foreach (var table in before.Keys.Where(after.Contains))
            Assert.Equal((table, before[table]), (table, await Fingerprint(table, oldColumns[table])));
    }
}
