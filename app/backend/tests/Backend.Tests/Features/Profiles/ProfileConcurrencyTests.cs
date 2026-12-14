using System.Collections.Concurrent;
using System.Data.Common;
using Backend.Application.Common.Storage;
using Backend.Application.Profiles;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Backend.Tests;

public sealed class ProfileConcurrencyTests : IAsyncLifetime
{
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private readonly BarrierStorage _storage = new();
    private static readonly byte[] Png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1];

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return;
        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = _database, Pooling = false }.ConnectionString;
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options;
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_database.Length == 0) return;
        await using var admin = new NpgsqlConnection(_adminConnection);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    private async Task<Guid> Seed()
    {
        await using var db = new ApplicationDbContext(_options);
        var user = new User { UserCode = "AVATAR01", FullName = "Avatar test", Email = "avatar@example.test", PasswordHash = "not-a-login-hash", MustChangePassword = false };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await Upload(db, user.Id);
        return user.Id;
    }

    private Task<ProfileCommandResult> Upload(ApplicationDbContext db, Guid id) =>
        new UploadMyAvatarHandler(new UserRepository(db), _storage, TimeProvider.System, NullLogger<UploadMyAvatarHandler>.Instance)
            .Handle(new(id, Png), default);

    [PostgresFact]
    public Task ConcurrentUploadsKeepOnlyTheReferencedObject() => Race(remove: false);

    [PostgresFact]
    public Task DeleteWaitingForUploadRemovesTheCommittedAvatar() => Race(remove: true);

    private async Task Race(bool remove)
    {
        var id = await Seed();
        await using var firstDb = new ApplicationDbContext(_options);
        await using var secondDb = new ApplicationDbContext(_options);
        // JWT validation can track this stale snapshot before the first request commits.
        await secondDb.Users.FindAsync(id);
        _storage.PauseNextSave = true;
        var first = Upload(firstDb, id);
        await _storage.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = remove
            ? new RemoveMyAvatarHandler(new UserRepository(secondDb), _storage, TimeProvider.System, NullLogger<RemoveMyAvatarHandler>.Instance).Handle(new(id), default)
            : Upload(secondDb, id);
        try
        {
            // Proceed when the second operation either finishes (the old bug) or actually waits on PostgreSQL's row lock.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await using var probe = new NpgsqlConnection(_adminConnection);
            await probe.OpenAsync(timeout.Token);
            while (!second.IsCompleted)
            {
                await using var query = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = @db AND cardinality(pg_blocking_pids(pid)) > 0)", probe);
                query.Parameters.AddWithValue("db", _database);
                if ((bool)(await query.ExecuteScalarAsync(timeout.Token))!) break;
                await Task.Delay(10, timeout.Token);
            }
        }
        finally { _storage.Release.TrySetResult(); }

        Assert.All(await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10)), result => Assert.Equal(ProfileCommandStatus.Ok, result.Status));
        await using var read = new ApplicationDbContext(_options);
        var key = (await read.Users.SingleAsync()).AvatarObjectKey;
        if (remove)
        {
            Assert.Null(key);
            Assert.Empty(_storage.Objects);
        }
        else
        {
            Assert.NotNull(key);
            Assert.Equal(key, Assert.Single(_storage.Objects).Key);
            Assert.Equal(Png, await _storage.ReadAsync(key));
        }
        Assert.Equal(3, await read.UserAuditEntries.CountAsync());
    }

    [PostgresFact]
    public async Task DatabaseFailureCleansNewObjectAndPreservesPreviousAvatar()
    {
        var id = await Seed();
        var previous = Assert.Single(_storage.Objects).Key;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>(_options).AddInterceptors(new FailingSave()).Options;
        await using var failing = new ApplicationDbContext(options);
        await Assert.ThrowsAsync<DbUpdateException>(() => Upload(failing, id));
        await AssertPrevious(id, previous);
    }

    [PostgresFact]
    public async Task StorageFailurePreservesPreviousAvatarAndAudit()
    {
        var id = await Seed();
        var previous = Assert.Single(_storage.Objects).Key;
        _storage.FailNextSave = true;
        await using var db = new ApplicationDbContext(_options);
        await Assert.ThrowsAsync<StorageUnavailableException>(() => Upload(db, id));
        await AssertPrevious(id, previous);
    }

    [PostgresFact]
    public Task DeleteDatabaseFailureKeepsTheReferencedObject() => FailedTransaction(remove: true, commit: false);

    [PostgresFact]
    public Task UploadCommitFailureCleansNewObjectAndKeepsTheReferencedObject() => FailedTransaction(remove: false, commit: true);

    [PostgresFact]
    public Task DeleteCommitFailureKeepsTheReferencedObject() => FailedTransaction(remove: true, commit: true);

    private async Task FailedTransaction(bool remove, bool commit)
    {
        var id = await Seed();
        var previous = Assert.Single(_storage.Objects).Key;
        IInterceptor failure = commit ? new FailingCommit() : new FailingSave();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>(_options).AddInterceptors(failure).Options;
        await using var db = new ApplicationDbContext(options);
        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            if (remove)
                await new RemoveMyAvatarHandler(new UserRepository(db), _storage, TimeProvider.System, NullLogger<RemoveMyAvatarHandler>.Instance).Handle(new(id), default);
            else
                await Upload(db, id);
        });
        await AssertPrevious(id, previous);
    }

    private async Task AssertPrevious(Guid id, string previous)
    {
        await using var read = new ApplicationDbContext(_options);
        Assert.Equal(previous, (await read.Users.SingleAsync(u => u.Id == id)).AvatarObjectKey);
        Assert.Equal(previous, Assert.Single(_storage.Objects).Key);
        Assert.Equal(Png, await _storage.ReadAsync(previous));
        Assert.Single(await read.UserAuditEntries.ToListAsync());
    }

    private sealed class FailingSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("Controlled avatar database failure");
    }

    private sealed class FailingCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("Controlled avatar commit failure");
    }

    private sealed class BarrierStorage : IAvatarStorage
    {
        public ConcurrentDictionary<string, byte[]> Objects { get; } = new();
        public bool PauseNextSave { get; set; }
        public bool FailNextSave { get; set; }
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task SaveAsync(string objectKey, byte[] content, string contentType, CancellationToken cancellationToken = default)
        {
            if (FailNextSave) { FailNextSave = false; throw new StorageUnavailableException("Controlled storage failure"); }
            if (PauseNextSave)
            {
                PauseNextSave = false;
                Entered.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            Objects[objectKey] = content;
        }

        public Task<byte[]?> ReadAsync(string objectKey, CancellationToken cancellationToken = default) => Task.FromResult(Objects.GetValueOrDefault(objectKey));
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default) { Objects.TryRemove(objectKey, out _); return Task.CompletedTask; }
    }
}
