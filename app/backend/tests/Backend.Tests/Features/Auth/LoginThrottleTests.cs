using System.Collections;
using System.Net;
using System.Reflection;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Application;
using Backend.Application.Auth;
using Backend.Application.Common.Security;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Users;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// A05 / PDR-082: giới hạn thử đăng nhập 5 lần/15 phút/email (kể cả email không tồn tại) và 20 lần/15 phút/IP -> 429 trung tính.
public sealed class LoginThrottleTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 11, 7, 0, 0, TimeSpan.Zero));
    private readonly ServiceProvider _provider;
    private readonly ISender _sender;

    public LoginThrottleTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, FakePasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, StubTokenIssuer>();
        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
        db.Users.Add(new User
        {
            UserCode = "22520099",
            FullName = "Nguyễn Thử Nghiệm",
            Email = "sv.throttle@qlkltn.local",
            PasswordHash = new FakePasswordHasher().Hash("MatKhau123"),
            Role = UserRole.Student,
            MustChangePassword = false
        });
        db.SaveChanges();

        _sender = _provider.GetRequiredService<ISender>();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task BlocksEmailAfterFiveFailuresForFifteenMinutesAndResetsAfterWindow()
    {
        for (var i = 0; i < 5; i++)
        {
            var fail = await _sender.Send(new LoginCommand(
                new LoginDto { Email = "sv.throttle@qlkltn.local", Password = "sai" }, "10.0.0.1"));
            Assert.False(fail.Success);
            Assert.Equal(LoginHandler.InvalidCredentialsMessage, fail.Message);
        }

        // Lần thứ 6 bị chặn ngay cả khi nhập đúng mật khẩu
        var blocked = await _sender.Send(new LoginCommand(
            new LoginDto { Email = "sv.throttle@qlkltn.local", Password = "MatKhau123" }, "10.0.0.2"));
        Assert.False(blocked.Success);
        Assert.Equal(LoginHandler.TooManyAttemptsMessage, blocked.Message);

        // Sau 15 phút + 1 giây được thử lại bình thường
        _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        var ok = await _sender.Send(new LoginCommand(
            new LoginDto { Email = "sv.throttle@qlkltn.local", Password = "MatKhau123" }, "10.0.0.2"));
        Assert.True(ok.Success);
    }

    [Fact]
    public async Task NonExistentEmailGetsSameNeutralThrottleMessageAfterFiveFailures()
    {
        for (var i = 0; i < 5; i++)
        {
            var fail = await _sender.Send(new LoginCommand(
                new LoginDto { Email = "khong.ton.tai@qlkltn.local", Password = "sai" }, "10.0.0.3"));
            Assert.False(fail.Success);
            Assert.Equal(LoginHandler.InvalidCredentialsMessage, fail.Message);
        }

        var blocked = await _sender.Send(new LoginCommand(
            new LoginDto { Email = "khong.ton.tai@qlkltn.local", Password = "sai" }, "10.0.0.3"));
        Assert.False(blocked.Success);
        Assert.Equal(LoginHandler.TooManyAttemptsMessage, blocked.Message);
    }

    [Fact]
    public async Task BlocksSourceIpAfterTwentyFailuresAcrossDifferentEmails()
    {
        for (var i = 0; i < 20; i++)
        {
            var fail = await _sender.Send(new LoginCommand(
                new LoginDto { Email = $"user{i}@qlkltn.local", Password = "sai" }, "10.0.0.9"));
            Assert.False(fail.Success);
            Assert.Equal(LoginHandler.InvalidCredentialsMessage, fail.Message);
        }

        var blockedFromSameIp = await _sender.Send(new LoginCommand(
            new LoginDto { Email = "sv.throttle@qlkltn.local", Password = "MatKhau123" }, "10.0.0.9"));
        Assert.False(blockedFromSameIp.Success);
        Assert.Equal(LoginHandler.TooManyAttemptsMessage, blockedFromSameIp.Message);

        var allowedFromOtherIp = await _sender.Send(new LoginCommand(
            new LoginDto { Email = "sv.throttle@qlkltn.local", Password = "MatKhau123" }, "10.0.0.10"));
        Assert.True(allowedFromOtherIp.Success);
    }

    [Fact]
    public async Task HttpLoginReturns429TooManyRequestsWithNeutralApiResponse()
    {
        await using var factory = new AuthApiTests.AuthApiFactory();
        using var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var fail = await client.PostAsJsonAsync("/api/auth/login",
                new LoginDto { Email = "ghost.429@qlkltn.local", Password = "wrong" });
            Assert.Equal(HttpStatusCode.Unauthorized, fail.StatusCode);
        }

        var throttled = await client.PostAsJsonAsync("/api/auth/login",
            new LoginDto { Email = "ghost.429@qlkltn.local", Password = "wrong" });
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);

        using var body = JsonDocument.Parse(await throttled.Content.ReadAsStringAsync());
        Assert.False(body.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(LoginHandler.TooManyAttemptsMessage, body.RootElement.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(true, "missing")]
    [InlineData(true, "wrong-password")]
    [InlineData(true, "inactive")]
    [InlineData(false, "missing")]
    [InlineData(false, "wrong-password")]
    [InlineData(false, "inactive")]
    public async Task ConcurrentFailuresCannotExceedEmailOrIpCeiling(bool sameEmail, string account)
    {
        const int attempts = 32;
        var users = new InMemoryUserRepository();
        for (var i = 0; i < (sameEmail ? 1 : attempts); i++)
        {
            if (account == "missing") continue;
            var user = users.Add($"SV{i}", $"user{i}@qlkltn.local", "correct", UserRole.Student, mustChange: false);
            user.IsActive = account != "inactive";
        }

        var ceiling = sameEmail ? InMemoryLoginThrottle.MaxFailuresPerEmail : InMemoryLoginThrottle.MaxFailuresPerIp;
        using var arrived = new CountdownEvent(ceiling);
        using var release = new ManualResetEventSlim();
        var hasher = new GatedPasswordHasher(arrived, release);
        var handler = new LoginHandler(users, hasher, new StubTokenIssuer(), _clock, new InMemoryLoginThrottle());
        var tasks = Enumerable.Range(0, attempts).Select(i => Task.Factory.StartNew(
            () => handler.Handle(new LoginCommand(new LoginDto
            {
                Email = sameEmail ? "  USER0@qlkltn.local " : $"user{i}@qlkltn.local",
                Password = account == "inactive" ? "correct" : "wrong"
            }, sameEmail ? $"10.0.0.{i}" : "10.0.0.1"), CancellationToken.None).GetAwaiter().GetResult(),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        bool ceilingArrived;
        try
        {
            // Keep the permitted attempts in password verification; the others must be rejected meanwhile.
            ceilingArrived = arrived.Wait(TimeSpan.FromSeconds(10));
        }
        finally
        {
            release.Set();
        }
        var results = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(ceilingArrived, "Permitted attempts must reach password verification.");
        Assert.All(results, result => Assert.False(result.Success));
        Assert.Equal(ceiling, results.Count(result => result.Message == LoginHandler.InvalidCredentialsMessage));
        Assert.Equal(attempts - ceiling, results.Count(result => result.Message == LoginHandler.TooManyAttemptsMessage));
    }

    [Fact]
    public async Task CorrectPasswordCannotBypassSlotsHeldByConcurrentFailures()
    {
        using var arrived = new CountdownEvent(InMemoryLoginThrottle.MaxFailuresPerEmail);
        using var release = new ManualResetEventSlim();
        var users = new InMemoryUserRepository();
        users.Add("SV0", "user@qlkltn.local", "correct", UserRole.Student, mustChange: false);
        var handler = new LoginHandler(users, new GatedPasswordHasher(arrived, release), new StubTokenIssuer(), _clock, new InMemoryLoginThrottle());
        var failures = Enumerable.Range(0, InMemoryLoginThrottle.MaxFailuresPerEmail).Select(_ => Task.Factory.StartNew(
            () => handler.Handle(new LoginCommand(new LoginDto { Email = "user@qlkltn.local", Password = "wrong" }, "10.0.0.1"),
                CancellationToken.None).GetAwaiter().GetResult(), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        try
        {
            Assert.True(arrived.Wait(TimeSpan.FromSeconds(10)));
            var correct = await handler.Handle(new LoginCommand(new LoginDto { Email = "user@qlkltn.local", Password = "correct" }, "10.0.0.2"), CancellationToken.None);
            Assert.False(correct.Success);
            Assert.Equal(LoginHandler.TooManyAttemptsMessage, correct.Message);
        }
        finally { release.Set(); }
        await Task.WhenAll(failures).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task SuccessfulLoginsResetEmailFailuresAndDoNotConsumeIpBudget()
    {
        var credentials = new LoginDto { Email = "sv.throttle@qlkltn.local", Password = "sai" };
        for (var i = 0; i < 4; i++)
            await _sender.Send(new LoginCommand(credentials, "10.0.0.1"));

        credentials.Password = "MatKhau123";
        for (var i = 0; i < 25; i++)
            Assert.True((await _sender.Send(new LoginCommand(credentials, "10.0.0.1"))).Success);

        credentials.Password = "sai";
        for (var i = 0; i < 5; i++)
            Assert.Equal(LoginHandler.InvalidCredentialsMessage,
                (await _sender.Send(new LoginCommand(credentials, "10.0.0.1"))).Message);
        Assert.Equal(LoginHandler.TooManyAttemptsMessage,
            (await _sender.Send(new LoginCommand(credentials, "10.0.0.2"))).Message);

        // Success clears only email failures: all nine previous failures still count against the IP.
        for (var i = 0; i < 11; i++)
            Assert.Equal(LoginHandler.InvalidCredentialsMessage, (await _sender.Send(new LoginCommand(
                new LoginDto { Email = $"ghost{i}@qlkltn.local", Password = "sai" }, "10.0.0.1"))).Message);
        Assert.Equal(LoginHandler.TooManyAttemptsMessage, (await _sender.Send(new LoginCommand(
            new LoginDto { Email = "another@qlkltn.local", Password = "sai" }, "10.0.0.1"))).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectedFailuresDoNotConsumeOtherBudgetOrExtendWindow(bool blockEmail)
    {
        var throttle = new InMemoryLoginThrottle();
        var now = _clock.GetUtcNow().UtcDateTime;
        var ceiling = blockEmail ? InMemoryLoginThrottle.MaxFailuresPerEmail : InMemoryLoginThrottle.MaxFailuresPerIp;
        for (var i = 0; i < ceiling; i++)
            Assert.True(RecordFailure(throttle, blockEmail ? "blocked" : $"email{i}", "ip", now));

        for (var i = 0; i < 25; i++)
            Assert.False(RecordFailure(throttle, blockEmail ? "blocked" : "other", blockEmail ? "other-ip" : "ip", now.AddMinutes(14)));

        var otherCeiling = blockEmail ? InMemoryLoginThrottle.MaxFailuresPerIp : InMemoryLoginThrottle.MaxFailuresPerEmail;
        for (var i = 0; i < otherCeiling; i++)
            Assert.True(RecordFailure(throttle, blockEmail ? $"fresh{i}" : "other", blockEmail ? "other-ip" : $"fresh-ip{i}", now.AddMinutes(14)));

        Assert.True(RecordFailure(throttle, blockEmail ? "blocked" : "email0", "ip", now + InMemoryLoginThrottle.Window));
    }

    [Fact]
    public void ExpiredEmailAndIpKeysAreRemovedIncludingKeysNeverQueriedAgain()
    {
        var throttle = new InMemoryLoginThrottle();
        var now = _clock.GetUtcNow().UtcDateTime;
        for (var i = 0; i < 63; i++)
            Assert.True(RecordFailure(throttle, $"made-up-{i}@example.test", $"10.1.0.{i}", now));

        Assert.True(RecordFailure(throttle, "new@example.test", "10.2.0.1", now + InMemoryLoginThrottle.Window));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var emailKeys = (IDictionary)typeof(InMemoryLoginThrottle).GetField("_emailFailures", flags)!.GetValue(throttle)!;
        var ipKeys = (IDictionary)typeof(InMemoryLoginThrottle).GetField("_ipFailures", flags)!.GetValue(throttle)!;
        Assert.Single(emailKeys.Keys);
        Assert.Single(ipKeys.Keys);
    }

    private static bool RecordFailure(InMemoryLoginThrottle throttle, string email, string ip, DateTime now)
    {
        if (!throttle.TryBeginAttempt(email, ip, now, out var id)) return false;
        throttle.CompleteAttempt(id, false);
        return true;
    }

    private sealed class GatedPasswordHasher(CountdownEvent arrived, ManualResetEventSlim release) : IPasswordHasher
    {
        private readonly FakePasswordHasher _inner = new();
        public string Hash(string password) => _inner.Hash(password);
        public string HashInitialPassword(string userCode) => _inner.HashInitialPassword(userCode);
        public bool Verify(string password, string hash)
        {
            arrived.Signal();
            if (!release.Wait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Concurrent login test was not released.");
            return _inner.Verify(password, hash);
        }
    }

    private sealed class StubTokenIssuer : IAccessTokenIssuer
    {
        public IssuedAccessToken Issue(User user) => new($"token-{user.Id}", DateTime.UtcNow.AddHours(1));
    }
}
