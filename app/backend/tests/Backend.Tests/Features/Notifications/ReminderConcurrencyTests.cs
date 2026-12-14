using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Notifications;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// QA-16 / D01 — nhiều worker gửi các lô người nhận chồng lấn trên PostgreSQL thật: mỗi người đúng một thông báo.
// Chỉ chạy khi đặt QLKLTN_TEST_POSTGRES.
public sealed class ReminderConcurrencyTests : IAsyncLifetime
{
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private DbContextOptions<ApplicationDbContext>? _options;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return;

        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = _database, MaxPoolSize = 50 }.ConnectionString;
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options;
        await using var context = new ApplicationDbContext(_options);
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_options is null) return;
        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(_adminConnection);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    [PostgresFact]
    public async Task OverlappingBatchesFromManyWorkersNotifyEveryRecipientExactlyOnce()
    {
        var users = Enumerable.Range(1, 5).Select(i => new User
        {
            UserCode = $"SV{i}", FullName = $"SV{i}", Email = $"sv{i}@x.vn", PasswordHash = "x", Role = UserRole.Student
        }).ToList();
        var round = new ThesisRound { Name = "Đợt", NormalizedName = "đợt", Program = "Văn bằng 1", PeriodLabel = "K" };
        await using (var context = new ApplicationDbContext(_options!))
        {
            context.Users.AddRange(users);
            context.ThesisRounds.Add(round);
            await context.SaveChangesAsync();
        }

        // Lô thứ n gồm n người đầu, nên mọi lô đều chồng lấn nhau; lặp nhiều khóa để có cả hai thứ tự thắng.
        foreach (var key in Enumerable.Range(1, 5).Select(i => $"k{i}"))
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var workers = Enumerable.Range(1, users.Count).Select(async size =>
            {
                await gate.Task;
                await using var context = new ApplicationDbContext(_options!);
                var batch = users.Take(size).ToList();
                return await new ReminderRepository(context).TrySendAsync(
                    batch.Select(u => new ReminderDispatch
                    {
                        RoundId = round.Id, Key = key, DueDate = new DateOnly(2026, 10, 1), RecipientUserId = u.Id
                    }).ToList(),
                    batch.Select(u => new Notification
                    {
                        RecipientUserId = u.Id, Kind = NotificationKinds.Deadline, Text = key, Href = "/",
                        CreatedAt = DateTime.UtcNow
                    }).ToList());
            }).ToArray();
            gate.SetResult();
            var sent = (await Task.WhenAll(workers)).SelectMany(ids => ids).ToList();

            Assert.Equal(users.Select(u => u.Id).Order(), sent.Order());
            await using var check = new ApplicationDbContext(_options!);
            Assert.Equal(users.Count, await check.Notifications.CountAsync(n => n.Text == key));
            Assert.Equal(users.Count, await check.ReminderDispatches.CountAsync(d => d.Key == key));
        }
    }
}
