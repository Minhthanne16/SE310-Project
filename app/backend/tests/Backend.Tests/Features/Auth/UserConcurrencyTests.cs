using Backend.Application.Auth;
using Backend.Application.Common.Email;
using Backend.Application.Common.Security;
using Backend.Application.Users;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Backend.Tests;

public sealed class UserConcurrencyTests : IAsyncLifetime
{
    private const string InitialStamp = "initial-test-stamp";
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero));
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;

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

    private async Task<Guid> SeedUser(bool withCode = false)
    {
        await using var db = new ApplicationDbContext(_options);
        var user = new User
        {
            UserCode = "22520001", FullName = "Student", Email = "student@example.test",
            PasswordHash = "hash:22520001", Role = UserRole.Student, SecurityStamp = InitialStamp
        };
        if (withCode)
        {
            user.ActivationCodeHash = "hash:123456";
            user.ActivationCodeSentAt = _clock.GetUtcNow().UtcDateTime;
            user.ActivationCodeExpiresAt = user.ActivationCodeSentAt.Value.AddMinutes(10);
        }
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private ChangeInitialPasswordHandler Activate(UserRepository users) =>
        new(users, new FakePasswordHasher(), new TestTokenIssuer(), _clock);

    private static ChangeInitialPasswordCommand Activation(Guid id, string code, string password = "newpassword1") =>
        new(id, InitialStamp, new ChangeInitialPasswordDto { CurrentPassword = "22520001", NewPassword = password, ActivationCode = code });

    [PostgresFact]
    public async Task StaleLoginAndProfileWritesPreservePasswordAndDisabledStatus()
    {
        var id = await SeedUser();
        await using var loginDb = new ApplicationDbContext(_options);
        await using var profileDb = new ApplicationDbContext(_options);
        await using var adminDb = new ApplicationDbContext(_options);
        var login = new UserRepository(loginDb);
        var profile = new UserRepository(profileDb);
        var admin = new UserRepository(adminDb);
        var loginUser = (await login.GetByIdAsync(id))!;
        var profileUser = (await profile.GetByIdAsync(id))!;
        var adminUser = (await admin.GetByIdAsync(id))!;
        adminUser.IsActive = false;
        adminUser.PasswordHash = "hash:resetpassword1";
        adminUser.SecurityStamp = "rotated";
        await admin.UpdateAsync(adminUser);

        loginUser.LastLoginAt = _clock.GetUtcNow().UtcDateTime;
        await login.UpdateAsync(loginUser);
        profileUser.Phone = "0123456789";
        await profile.UpdateAsync(profileUser, new UserAuditEntry { TargetUserId = id, TargetUserCode = profileUser.UserCode, ActorUserId = id, Action = UserAuditActions.Updated });

        await using var read = new ApplicationDbContext(_options);
        var saved = await read.Users.SingleAsync();
        Assert.False(saved.IsActive);
        Assert.Equal("hash:resetpassword1", saved.PasswordHash);
        Assert.Equal("rotated", saved.SecurityStamp);
        Assert.Equal(loginUser.LastLoginAt, saved.LastLoginAt);
        Assert.Equal(profileUser.Phone, saved.Phone);
        Assert.Single(await read.UserAuditEntries.ToListAsync());
    }

    [PostgresFact]
    public async Task EmailChangeInvalidatesTrackedPendingSessionAndActivationCode()
    {
        var id = await SeedUser(withCode: true);
        await using var authDb = new ApplicationDbContext(_options);
        await using var adminDb = new ApplicationDbContext(_options);
        var auth = new UserRepository(authDb);
        var snapshot = (await auth.GetByIdAsync(id))!;
        var oldStamp = snapshot.SecurityStamp;
        var changed = await new UpdateUserHandler(new UserRepository(adminDb), _clock).Handle(
            new(Guid.NewGuid(), id, new UpdateUserDto { FullName = "Student", Email = "new@example.test", ClassName = "Class" }), default);
        Assert.Equal(UserCommandStatus.Ok, changed.Status);
        var email = new CapturingEmailSender();
        var resend = new SendActivationCodeHandler(auth, new FakePasswordHasher(), new FixedCodeGenerator("654321"), email, _clock, NullLogger<SendActivationCodeHandler>.Instance);
        Assert.False((await Activate(auth).Handle(Activation(id, "123456"), default)).Success);
        Assert.Equal(SendActivationCodeStatus.NotRequired, (await resend.Handle(new(id, oldStamp), default)).Status);
        Assert.Empty(email.Sent);
        await using var read = new ApplicationDbContext(_options);
        var saved = await read.Users.SingleAsync();
        Assert.NotEqual(oldStamp, saved.SecurityStamp);
        Assert.Equal("new@example.test", saved.Email);
        Assert.Null(saved.ActivationCodeHash);
        Assert.True(saved.MustChangePassword);
        Assert.Equal("hash:22520001", saved.PasswordHash);
    }

    [PostgresFact]
    public async Task SameActivationCodeCanOnlyBeConsumedOnce()
    {
        var id = await SeedUser(withCode: true);
        await using var firstDb = new ApplicationDbContext(_options);
        await using var secondDb = new ApplicationDbContext(_options);
        var first = new UserRepository(firstDb);
        var second = new UserRepository(secondDb);
        await first.GetByIdAsync(id);
        await second.GetByIdAsync(id);
        var results = await Task.WhenAll(
            Activate(first).Handle(Activation(id, "123456"), default),
            Activate(second).Handle(Activation(id, "123456", "newpassword2"), default));
        Assert.Single(results, result => result.Success);
        await using var read = new ApplicationDbContext(_options);
        var saved = await read.Users.SingleAsync();
        Assert.False(saved.MustChangePassword);
        Assert.Null(saved.ActivationCodeHash);
        Assert.Equal(results[0].Success ? "hash:newpassword1" : "hash:newpassword2", saved.PasswordHash);
    }

    [PostgresFact]
    public async Task ConcurrentWrongCodesCountBothAttempts()
    {
        var id = await SeedUser(withCode: true);
        await using var firstDb = new ApplicationDbContext(_options);
        await using var secondDb = new ApplicationDbContext(_options);
        var first = new UserRepository(firstDb);
        var second = new UserRepository(secondDb);
        await first.GetByIdAsync(id);
        await second.GetByIdAsync(id);
        var results = await Task.WhenAll(
            Activate(first).Handle(Activation(id, "111111"), default),
            Activate(second).Handle(Activation(id, "222222"), default));
        Assert.All(results, result => Assert.False(result.Success));
        await using var read = new ApplicationDbContext(_options);
        Assert.Equal(2, (await read.Users.SingleAsync()).ActivationCodeFailedAttempts);
    }

    [PostgresFact]
    public async Task ConcurrentSendsRespectCooldown()
    {
        var id = await SeedUser();
        await using var firstDb = new ApplicationDbContext(_options);
        await using var secondDb = new ApplicationDbContext(_options);
        var first = new UserRepository(firstDb);
        var second = new UserRepository(secondDb);
        await first.GetByIdAsync(id);
        await second.GetByIdAsync(id);
        var firstEmail = new CapturingEmailSender();
        var secondEmail = new CapturingEmailSender();
        var firstHandler = new SendActivationCodeHandler(first, new FakePasswordHasher(), new FixedCodeGenerator("123456"), firstEmail, _clock, NullLogger<SendActivationCodeHandler>.Instance);
        var secondHandler = new SendActivationCodeHandler(second, new FakePasswordHasher(), new FixedCodeGenerator("654321"), secondEmail, _clock, NullLogger<SendActivationCodeHandler>.Instance);
        var results = await Task.WhenAll(firstHandler.Handle(new(id, InitialStamp), default), secondHandler.Handle(new(id, InitialStamp), default));
        Assert.Single(results, result => result.Status == SendActivationCodeStatus.Sent);
        Assert.Single(results, result => result.Status == SendActivationCodeStatus.TooSoon);
        Assert.Single(firstEmail.Sent.Concat(secondEmail.Sent));
    }

    [PostgresFact]
    public async Task LateEmailFailureDoesNotClearReplacementCode()
    {
        var id = await SeedUser();
        await using var firstDb = new ApplicationDbContext(_options);
        await using var secondDb = new ApplicationDbContext(_options);
        var email = new DelayedFailingEmailSender();
        var first = new SendActivationCodeHandler(new UserRepository(firstDb), new FakePasswordHasher(), new FixedCodeGenerator("123456"), email, _clock, NullLogger<SendActivationCodeHandler>.Instance);
        var second = new SendActivationCodeHandler(new UserRepository(secondDb), new FakePasswordHasher(), new FixedCodeGenerator("654321"), new CapturingEmailSender(), _clock, NullLogger<SendActivationCodeHandler>.Instance);
        var pending = first.Handle(new(id, InitialStamp), default);
        await email.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            _clock.Advance(TimeSpan.FromSeconds(61));
            Assert.Equal(SendActivationCodeStatus.Sent, (await second.Handle(new(id, InitialStamp), default).WaitAsync(TimeSpan.FromSeconds(10))).Status);
        }
        finally
        {
            email.Fail.SetResult();
        }
        Assert.Equal(SendActivationCodeStatus.DeliveryFailed, (await pending).Status);
        await using var read = new ApplicationDbContext(_options);
        Assert.Equal("hash:654321", (await read.Users.SingleAsync()).ActivationCodeHash);
    }

    [PostgresFact]
    public async Task ResetLinkCannotChangePasswordAfterAccountIsDisabled()
    {
        var id = await SeedUser();
        await using var resetDb = new ApplicationDbContext(_options);
        var user = (await new UserRepository(resetDb).GetByIdAsync(id))!;
        user.MustChangePassword = false;
        var token = new PasswordResetToken
        {
            UserId = id, TokenHash = "test-token-hash", SecurityStamp = user.SecurityStamp,
            ExpiresAt = _clock.GetUtcNow().UtcDateTime.AddMinutes(10)
        };
        resetDb.PasswordResetTokens.Add(token);
        await resetDb.SaveChangesAsync();
        await using var adminDb = new ApplicationDbContext(_options);
        var admin = new UserRepository(adminDb);
        var disabled = await new SetUserStatusHandler(admin, _clock).Handle(new(Guid.NewGuid(), id, false), default);
        Assert.Equal(UserCommandStatus.Ok, disabled.Status);
        user.PasswordHash = "hash:newpassword1";
        user.SecurityStamp = "new-stamp";
        var success = await new PasswordResetRepository(resetDb, _clock).CompleteResetAsync(user, token,
            new UserAuditEntry { TargetUserId = id, TargetUserCode = user.UserCode, ActorUserId = id, Action = UserAuditActions.PasswordResetByLink });
        Assert.False(success);
        await using var read = new ApplicationDbContext(_options);
        var saved = await read.Users.SingleAsync();
        Assert.False(saved.IsActive);
        Assert.Equal("hash:22520001", saved.PasswordHash);
        Assert.Null((await read.PasswordResetTokens.SingleAsync()).UsedAt);
        Assert.Equal(UserAuditActions.Disabled, (await read.UserAuditEntries.SingleAsync()).Action);
    }

    [PostgresFact]
    public async Task ResetLinkExpiringWhileWaitingForAccountLockIsRejected()
    {
        var id = await SeedUser();
        await using var resetDb = new ApplicationDbContext(_options);
        var user = (await new UserRepository(resetDb).GetByIdAsync(id))!;
        user.MustChangePassword = false;
        resetDb.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = id,
            TokenHash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("raw-token"u8)),
            SecurityStamp = user.SecurityStamp,
            ExpiresAt = _clock.GetUtcNow().UtcDateTime.AddSeconds(1)
        });
        await resetDb.SaveChangesAsync();

        await using var blockerDb = new ApplicationDbContext(_options);
        await using var blocker = await blockerDb.Database.BeginTransactionAsync();
        await blockerDb.Database.ExecuteSqlAsync($"SELECT 1 FROM \"Users\" WHERE \"Id\" = {id} FOR UPDATE");

        var handler = new ResetPasswordWithTokenHandler(new PasswordResetRepository(resetDb, _clock),
            new UserRepository(resetDb), new FakePasswordHasher(), _clock);
        var pending = handler.Handle(new(new ResetPasswordWithTokenDto
        {
            Token = "raw-token", NewPassword = "newpassword1"
        }), default);
        Assert.False(pending.IsCompleted);
        _clock.Advance(TimeSpan.FromSeconds(2));
        await blocker.CommitAsync();

        var result = await pending.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(result.Success);
        Assert.Equal(PasswordResetStatuses.Expired, result.Data!.Status);
        await using var read = new ApplicationDbContext(_options);
        Assert.Equal("hash:22520001", (await read.Users.SingleAsync()).PasswordHash);
        Assert.Null((await read.PasswordResetTokens.SingleAsync()).UsedAt);
        Assert.Empty(await read.UserAuditEntries.ToListAsync());
    }

    [PostgresFact]
    public async Task ConcurrentResetRequestsCannotExceedFifthRequestForOneEmail()
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        await using (var setup = new ApplicationDbContext(_options))
        {
            setup.PasswordResetRequests.AddRange(Enumerable.Range(0, 4).Select(i => new PasswordResetRequest
            {
                EmailHash = "same-email-hash", Source = $"prior-{i}", CreatedAt = now.AddMinutes(-5 + i)
            }));
            await setup.SaveChangesAsync();
        }

        var accepted = await Task.WhenAll(Enumerable.Range(0, 10).Select(async i =>
        {
            await using var db = new ApplicationDbContext(_options);
            return await new PasswordResetRepository(db, _clock).TryRecordRequestAsync(new PasswordResetRequest
            {
                EmailHash = "same-email-hash", Source = $"concurrent-{i}", CreatedAt = now
            }, PasswordResetPolicy.Limits);
        }));

        Assert.Single(accepted, result => result);
        await using var read = new ApplicationDbContext(_options);
        Assert.Equal(5, await read.PasswordResetRequests.CountAsync());
    }

    [PostgresFact]
    public async Task ConcurrentResetRequestsCannotExceedTwentiethRequestForOneSource()
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        await using (var setup = new ApplicationDbContext(_options))
        {
            setup.PasswordResetRequests.AddRange(Enumerable.Range(0, 19).Select(i => new PasswordResetRequest
            {
                EmailHash = $"prior-email-{i}", Source = "shared-source", CreatedAt = now.AddMinutes(-2)
            }));
            await setup.SaveChangesAsync();
        }

        var accepted = await Task.WhenAll(Enumerable.Range(0, 10).Select(async i =>
        {
            await using var db = new ApplicationDbContext(_options);
            return await new PasswordResetRepository(db, _clock).TryRecordRequestAsync(new PasswordResetRequest
            {
                EmailHash = $"concurrent-email-{i}", Source = "shared-source", CreatedAt = now
            }, PasswordResetPolicy.Limits);
        }));

        Assert.Single(accepted, result => result);
        await using var read = new ApplicationDbContext(_options);
        Assert.Equal(20, await read.PasswordResetRequests.CountAsync());
    }

    [PostgresFact]
    public async Task EmailChangeInvalidatesPreviouslyResolvedResetLinkAndNormalPasswordRequest()
    {
        var id = await SeedUser();
        await using var resetDb = new ApplicationDbContext(_options);
        var resetUser = (await new UserRepository(resetDb).GetByIdAsync(id))!;
        resetUser.MustChangePassword = false;
        var token = new PasswordResetToken
        {
            UserId = id, TokenHash = "test-token-hash", SecurityStamp = resetUser.SecurityStamp,
            ExpiresAt = _clock.GetUtcNow().UtcDateTime.AddMinutes(10)
        };
        resetDb.PasswordResetTokens.Add(token);
        await resetDb.SaveChangesAsync();
        await using var authDb = new ApplicationDbContext(_options);
        var auth = new UserRepository(authDb);
        var snapshot = (await auth.GetByIdAsync(id))!;
        var oldStamp = snapshot.SecurityStamp;
        await using var adminDb = new ApplicationDbContext(_options);
        var changed = await new UpdateUserHandler(new UserRepository(adminDb), _clock).Handle(
            new(Guid.NewGuid(), id, new UpdateUserDto { FullName = "Student", Email = "new@example.test", ClassName = "Class" }), default);
        Assert.Equal(UserCommandStatus.Ok, changed.Status);
        var passwordChange = await new ChangePasswordHandler(auth, new FakePasswordHasher(), new TestTokenIssuer(), _clock).Handle(
            new(id, oldStamp, new ChangePasswordDto { CurrentPassword = "22520001", NewPassword = "newpassword1" }), default);
        Assert.False(passwordChange.Success);
        resetUser.PasswordHash = "hash:newpassword2";
        resetUser.SecurityStamp = "new-stamp";
        Assert.False(await new PasswordResetRepository(resetDb, _clock).CompleteResetAsync(resetUser, token,
            new UserAuditEntry { TargetUserId = id, TargetUserCode = resetUser.UserCode, ActorUserId = id, Action = UserAuditActions.PasswordResetByLink }));
        await using var read = new ApplicationDbContext(_options);
        var saved = await read.Users.SingleAsync();
        Assert.Equal("hash:22520001", saved.PasswordHash);
        Assert.NotEqual(oldStamp, saved.SecurityStamp);
        Assert.Null((await read.PasswordResetTokens.SingleAsync()).UsedAt);
    }

    [PostgresFact]
    public async Task DifferentResetLinksCanOnlyChangePasswordOnceAndPreserveProfile()
    {
        var id = await SeedUser();
        var now = _clock.GetUtcNow().UtcDateTime;
        await using var setup = new ApplicationDbContext(_options);
        var account = await setup.Users.SingleAsync();
        account.MustChangePassword = false;
        var tokens = new[] { "token-one", "token-two" }.Select(hash => new PasswordResetToken
        {
            UserId = id, TokenHash = hash, SecurityStamp = account.SecurityStamp, ExpiresAt = now.AddMinutes(10)
        }).ToArray();
        setup.PasswordResetTokens.AddRange(tokens);
        await setup.SaveChangesAsync();

        await using var firstDb = new ApplicationDbContext(_options);
        await using var secondDb = new ApplicationDbContext(_options);
        var firstUser = (await new UserRepository(firstDb).GetByIdAsync(id))!;
        var secondUser = (await new UserRepository(secondDb).GetByIdAsync(id))!;
        account.Phone = "0123456789";
        await new UserRepository(setup).UpdateAsync(account);

        Task<bool> Reset(ApplicationDbContext db, User user, PasswordResetToken token, string password)
        {
            user.PasswordHash = password;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            return new PasswordResetRepository(db, _clock).CompleteResetAsync(user, token,
                new UserAuditEntry { TargetUserId = id, TargetUserCode = user.UserCode, ActorUserId = id, Action = UserAuditActions.PasswordResetByLink });
        }

        var results = await Task.WhenAll(
            Reset(firstDb, firstUser, tokens[0], "hash:newpassword1"),
            Reset(secondDb, secondUser, tokens[1], "hash:newpassword2"));
        Assert.Single(results, result => result);
        await using var read = new ApplicationDbContext(_options);
        var saved = await read.Users.SingleAsync();
        Assert.Equal(account.Phone, saved.Phone);
        Assert.Equal(results[0] ? "hash:newpassword1" : "hash:newpassword2", saved.PasswordHash);
        Assert.All(await read.PasswordResetTokens.ToListAsync(), token => Assert.NotNull(token.UsedAt));
        Assert.Equal(UserAuditActions.PasswordResetByLink, (await read.UserAuditEntries.SingleAsync()).Action);
    }

    [PostgresFact]
    public async Task ParticipantOnlyAccountRejectsDeletionWithoutDisablingOrWritingAudit()
    {
        var id = await SeedUser();
        await using var db = new ApplicationDbContext(_options);
        var round = new ThesisRound { Name = "Round", NormalizedName = "round", Program = "Văn bằng 1", PeriodLabel = "2026" };
        db.ThesisRounds.Add(round);
        db.RoundParticipants.Add(new RoundParticipant { RoundId = round.Id, UserId = id, Kind = ParticipantKind.Student });
        await db.SaveChangesAsync();
        var repo = new UserRepository(db);
        var before = await db.Users.AsNoTracking().SingleAsync();
        Assert.Contains(id, await repo.GetUserIdsWithRelatedDataAsync([id]));
        var result = await new DeleteUserHandler(repo, _clock).Handle(new(Guid.NewGuid(), id), default);
        Assert.Equal(UserCommandStatus.Conflict, result.Status);
        Assert.False(result.Response.Success);
        Assert.Null(result.Response.Data);
        var saved = await db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(before.IsActive, saved.IsActive);
        Assert.Equal(before.SecurityStamp, saved.SecurityStamp);
        Assert.Equal(before.UpdatedAt, saved.UpdatedAt);
        Assert.Single(await db.RoundParticipants.ToListAsync());
        Assert.Empty(await db.UserAuditEntries.ToListAsync());
    }

    [PostgresFact]
    public async Task CreatedAuditAllowsTargetDeletionButProtectsItsActor()
    {
        var id = await SeedUser();
        var actor = Guid.NewGuid();
        var unrelated = Guid.NewGuid();
        await using var db = new ApplicationDbContext(_options);
        db.UserAuditEntries.Add(new UserAuditEntry
        {
            TargetUserId = id, TargetUserCode = "22520001", ActorUserId = actor, Action = UserAuditActions.Created
        });
        await db.SaveChangesAsync();
        var repo = new UserRepository(db);

        var referenced = await repo.GetUserIdsWithRelatedDataAsync([id, actor, unrelated]);
        Assert.Equal([actor], referenced);
        var result = await new DeleteUserHandler(repo, _clock).Handle(new(actor, id), default);
        Assert.Equal(UserCommandStatus.Ok, result.Status);
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Equal(2, await db.UserAuditEntries.CountAsync());
    }

    [PostgresFact]
    public async Task NonCreatedTargetAuditPreventsDeletionWithoutChangingAccountOrHistory()
    {
        var id = await SeedUser();
        var actor = Guid.NewGuid();
        var unrelated = Guid.NewGuid();
        await using var db = new ApplicationDbContext(_options);
        var before = await db.Users.AsNoTracking().SingleAsync();
        var audit = new UserAuditEntry
        {
            TargetUserId = id, TargetUserCode = before.UserCode, ActorUserId = actor, Action = UserAuditActions.Updated
        };
        db.UserAuditEntries.Add(audit);
        await db.SaveChangesAsync();
        var repo = new UserRepository(db);

        var referenced = await repo.GetUserIdsWithRelatedDataAsync([id, actor, unrelated]);
        Assert.Contains(id, referenced);
        Assert.Contains(actor, referenced);
        Assert.DoesNotContain(unrelated, referenced);
        var result = await new DeleteUserHandler(repo, _clock).Handle(new(actor, id), default);
        Assert.Equal(UserCommandStatus.Conflict, result.Status);
        var saved = await db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(before.IsActive, saved.IsActive);
        Assert.Equal(before.SecurityStamp, saved.SecurityStamp);
        Assert.Equal(before.UpdatedAt, saved.UpdatedAt);
        Assert.Equal(audit.Id, (await db.UserAuditEntries.SingleAsync()).Id);
    }

    [PostgresFact]
    public async Task AccountWithoutBusinessDataCanStillBeDeleted()
    {
        var id = await SeedUser();
        await using var db = new ApplicationDbContext(_options);
        var result = await new DeleteUserHandler(new UserRepository(db), _clock).Handle(new(Guid.NewGuid(), id), default);
        Assert.Equal(DeleteUserHandler.Deleted, result.Response.Data!.Result);
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Equal(UserAuditActions.Deleted, (await db.UserAuditEntries.SingleAsync()).Action);
    }

    private sealed class DelayedFailingEmailSender : IEmailSender
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Fail { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task SendAsync(string to, string subject, string text, CancellationToken cancellationToken = default)
        {
            Started.SetResult();
            await Fail.Task.WaitAsync(cancellationToken);
            throw new InvalidOperationException("Test delivery failure");
        }
    }

    private sealed class TestTokenIssuer : IAccessTokenIssuer
    {
        public IssuedAccessToken Issue(User user) => new($"token-for-{user.Id}", DateTime.UtcNow.AddHours(1));
    }
}
