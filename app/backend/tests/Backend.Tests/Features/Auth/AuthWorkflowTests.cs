using System.Net.Mail;
using Backend.Application;
using Backend.Application.Auth;
using Backend.Application.Common.Email;
using Backend.Application.Common.Security;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Backend.Tests;

public sealed class AuthWorkflowTests
{
    private const string Code = "123456";
    private readonly InMemoryUserRepository _users = new();
    private readonly CapturingEmailSender _emails = new();
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 10, 24, 8, 0, 0, TimeSpan.Zero));
    private readonly ISender _sender;

    public AuthWorkflowTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddSingleton<IUserRepository>(_users);
        services.AddSingleton<IPasswordHasher, FakePasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, FakeTokenIssuer>();
        services.AddSingleton<IEmailSender>(_emails);
        services.AddSingleton<IActivationCodeGenerator>(new FixedCodeGenerator(Code));
        services.AddSingleton<TimeProvider>(_clock);
        _sender = services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    [Fact]
    public async Task LoginSucceedsWithCaseInsensitiveEmailAndReturnsUser()
    {
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = "  AN.NV@truong.edu.vn ", Password = "matkhau123" }));

        Assert.True(result.Success);
        Assert.Equal(user.Id, result.Data!.User.Id);
        Assert.Equal(AppRoles.Student, result.Data.User.Role);
        Assert.False(result.Data.User.MustChangePassword);
        Assert.Equal($"token-for-{user.Id}", result.Data.AccessToken.Value);
        Assert.NotNull(user.LastLoginAt);
    }

    [Fact]
    public async Task StudentWithLegacyMustChangeFlagLogsStraightIn()
    {
        // Sinh viên cũ đã có mật khẩu khác MSSV: cờ cũ bị bỏ qua (PDR-083).
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: true);

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = "an.nv@truong.edu.vn", Password = "matkhau123" }));

        Assert.True(result.Success);
        Assert.False(result.Data!.User.MustChangePassword);
        Assert.Equal("Đăng nhập thành công", result.Message);
        Assert.True(user.MustChangePassword); // dữ liệu cũ không bị sửa
    }

    [Fact]
    public async Task StudentWithLegacyFlagAndMssvPasswordIsRefused()
    {
        // MSSV công khai nên không đủ làm mật khẩu; sinh viên dùng Quên mật khẩu hoặc nhờ Giáo vụ đặt lại.
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "22520001", UserRole.Student, mustChange: true);

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = "an.nv@truong.edu.vn", Password = "22520001" }));

        Assert.False(result.Success);
        Assert.Equal(LoginHandler.LegacyInitialPasswordMessage, result.Message);
        Assert.Null(user.LastLoginAt);
    }

    [Fact]
    public async Task StudentWithoutLegacyFlagMayStillUseMssvPassword()
    {
        // Tài khoản mẫu phát triển (DataSeeder) có mật khẩu bằng mã nhưng không mang cờ cũ.
        _users.Add("22520001", "an.nv@truong.edu.vn", "22520001", UserRole.Student, mustChange: false);

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = "an.nv@truong.edu.vn", Password = "22520001" }));

        Assert.True(result.Success);
    }

    [Fact]
    public async Task LecturerResetToInitialPasswordMustStillChangeIt()
    {
        _users.Add("GV0001", "binh@truong.edu.vn", "GV0001", UserRole.Lecturer, mustChange: true);

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = "binh@truong.edu.vn", Password = "GV0001" }));

        Assert.True(result.Success);
        Assert.True(result.Data!.User.MustChangePassword);
    }

    [Theory]
    [InlineData("an.nv@truong.edu.vn", "sai-mat-khau1")]
    [InlineData("khong.ton.tai@truong.edu.vn", "matkhau123")]
    public async Task LoginFailsWithOneGenericMessage(string email, string password)
    {
        _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = email, Password = password }));

        Assert.False(result.Success);
        Assert.Equal(LoginHandler.InvalidCredentialsMessage, result.Message);
    }

    [Fact]
    public async Task LoginRejectsDeactivatedAccount()
    {
        var user = _users.Add("GV001", "gv@truong.edu.vn", "matkhau123", UserRole.Lecturer, mustChange: false);
        user.IsActive = false;

        var result = await _sender.Send(new LoginCommand(new LoginDto { Email = "gv@truong.edu.vn", Password = "matkhau123" }));

        Assert.False(result.Success);
        Assert.Equal(LoginHandler.InvalidCredentialsMessage, result.Message);
    }

    [Fact]
    public async Task LoginRequiresEmailAndPassword()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _sender.Send(new LoginCommand(new LoginDto { Email = "", Password = "" })));
    }

    [Fact]
    public async Task SendActivationCodeEmailsHashedCodeToAccountEmail()
    {
        var user = NewStudentWithInitialPassword();

        var result = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        Assert.Equal(SendActivationCodeStatus.Sent, result.Status);
        var email = Assert.Single(_emails.Sent);
        Assert.Equal(user.Email, email.To);
        Assert.Contains(Code, email.Text);
        Assert.Equal($"hash:{Code}", user.ActivationCodeHash);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddMinutes(10), user.ActivationCodeExpiresAt);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddSeconds(60), result.Response.Data!.ResendAvailableAt);
    }

    [Fact]
    public async Task SendActivationCodeEnforcesResendCooldown()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        var tooSoon = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));
        _clock.Advance(TimeSpan.FromSeconds(61));
        var later = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        Assert.Equal(SendActivationCodeStatus.TooSoon, tooSoon.Status);
        Assert.Equal(SendActivationCodeStatus.Sent, later.Status);
        Assert.Equal(2, _emails.Sent.Count);
    }

    [Fact]
    public async Task SendActivationCodeWorksForStudentsWithoutThePendingFlag()
    {
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);

        var result = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        Assert.Equal(SendActivationCodeStatus.Sent, result.Status);
        Assert.Equal(user.Email, Assert.Single(_emails.Sent).To);
    }

    [Fact]
    public async Task SendActivationCodeRefusesAStudentWithoutAnEmail()
    {
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);
        user.Email = " ";

        var result = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        Assert.Equal(SendActivationCodeStatus.NotRequired, result.Status);
        Assert.Contains("Gmail", result.Response.Message);
        Assert.Null(user.ActivationCodeHash);
        Assert.Empty(_emails.Sent);
    }

    [Fact]
    public async Task SendActivationCodeIsNotForStaff()
    {
        var user = _users.Add("GV0001", "binh@truong.edu.vn", "matkhau123", UserRole.Lecturer, mustChange: false);

        var result = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        Assert.Equal(SendActivationCodeStatus.NotRequired, result.Status);
        Assert.Empty(_emails.Sent);
    }

    [Fact]
    public async Task SendActivationCodeDeliveryFailureDiscardsCodeAndAllowsImmediateRetry()
    {
        var user = NewStudentWithInitialPassword();
        _emails.FailNext = true;

        var failed = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));
        var retry = await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        Assert.Equal(SendActivationCodeStatus.DeliveryFailed, failed.Status);
        Assert.Equal(SendActivationCodeStatus.Sent, retry.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SmtpFailureLogsNoActivationCodeBodyOrNestedException(bool nested)
    {
        var user = NewStudentWithInitialPassword();
        var email = new SecretLeakingEmailSender(nested);
        var logger = new CapturingSecurityLogger<SendActivationCodeHandler>();
        var handler = new SendActivationCodeHandler(_users, new FakePasswordHasher(), new FixedCodeGenerator(Code), email, _clock, logger);

        var result = await handler.Handle(new SendActivationCodeCommand(user.Id, user.SecurityStamp), CancellationToken.None);
        var log = await logger.Written.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(SendActivationCodeStatus.DeliveryFailed, result.Status);
        Assert.False(result.Response.Success);
        Assert.Null(user.ActivationCodeHash);
        Assert.Null(user.ActivationCodeSentAt);
        Assert.Null(log.Exception);
        Assert.Equal(LogLevel.Error, log.Level);
        Assert.Contains(user.Id.ToString(), log.Message);
        Assert.Contains(nested ? nameof(InvalidOperationException) : nameof(SmtpException), log.Message);
        if (!nested) Assert.Contains(nameof(SmtpStatusCode.GeneralFailure), log.Message);
        Assert.Contains(Code, email.Body);
        Assert.DoesNotContain(Code, log.Message + log.Properties);
        Assert.DoesNotContain(email.Body, log.Message + log.Properties);
        Assert.DoesNotContain(SecretLeakingEmailSender.Secrets, log.Message + log.Properties);
        Assert.DoesNotContain(Code, result.Response.Message);
    }

    [Fact]
    public async Task StudentOtpPasswordChangeClearsCodeAndRotatesSecurityStamp()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));
        var oldStamp = user.SecurityStamp;

        var result = await ChangePassword(user, "22520001", "matkhau123", Code);

        Assert.True(result.Success);
        Assert.False(result.Data!.User.MustChangePassword);
        Assert.NotEqual(oldStamp, user.SecurityStamp);
        Assert.Equal("hash:matkhau123", user.PasswordHash);
        Assert.Null(user.ActivationCodeHash);
    }

    [Fact]
    public async Task ChangeInitialPasswordRejectsWrongCurrentPassword()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        var result = await ChangePassword(user, "sai", "matkhau123", Code);

        Assert.False(result.Success);
        Assert.True(user.MustChangePassword);
        Assert.Equal(0, user.ActivationCodeFailedAttempts);
    }

    [Fact]
    public async Task ChangeInitialPasswordRequiresACodeToHaveBeenSent()
    {
        var user = NewStudentWithInitialPassword();

        var result = await ChangePassword(user, "22520001", "matkhau123", Code);

        Assert.False(result.Success);
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public async Task ChangeInitialPasswordRejectsWrongCodeAndCountsAttempts()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        var result = await ChangePassword(user, "22520001", "matkhau123", "000000");

        Assert.False(result.Success);
        Assert.Equal(1, user.ActivationCodeFailedAttempts);
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public async Task FifthWrongCodeInvalidatesTheCode()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));
        for (var i = 0; i < 5; i++)
            await ChangePassword(user, "22520001", "matkhau123", "000000");

        var result = await ChangePassword(user, "22520001", "matkhau123", Code);

        Assert.False(result.Success);
        Assert.Null(user.ActivationCodeHash);
        Assert.True(user.MustChangePassword);
        Assert.Equal(SendActivationCodeStatus.TooSoon, (await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp))).Status);
        _clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(SendActivationCodeStatus.Sent, (await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp))).Status);
    }

    [Fact]
    public async Task ExpiredCodeIsRejected()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));
        _clock.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));

        var result = await ChangePassword(user, "22520001", "matkhau123", Code);

        Assert.False(result.Success);
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public async Task ChangeInitialPasswordRejectsUserCodeAsNewPassword()
    {
        var user = _users.Add("sv22520001", "an.nv@truong.edu.vn", "tam12345", UserRole.Student, mustChange: true);
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));

        var result = await ChangePassword(user, "tam12345", "sv22520001", Code);

        Assert.False(result.Success);
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public async Task ChangeInitialPasswordIsOnlyForAccountsThatMustChange()
    {
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);

        var result = await ChangePassword(user, "matkhau123", "matkhau456", Code);

        Assert.False(result.Success);
    }

    [Theory]
    [InlineData("abc1234", Code)]    // ngắn hơn 8 ký tự
    [InlineData("abcdefgh", Code)]   // không có số
    [InlineData("12345678", Code)]   // không có chữ
    [InlineData("22520001", Code)]   // trùng mật khẩu hiện tại
    // Mã rỗng hợp lệ ở bước kiểm tra đầu vào (GV/Giáo vụ không cần mã, PDR-055); sinh viên bị chặn ở handler.
    [InlineData("matkhau123", "12a456")]
    [InlineData("matkhau123", "12345")]
    public async Task ChangeInitialPasswordValidatesInput(string newPassword, string code)
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sender.Send(new ChangeInitialPasswordCommand(Guid.NewGuid(), "test-stamp",
            new ChangeInitialPasswordDto { CurrentPassword = "22520001", NewPassword = newPassword, ActivationCode = code })));
    }

    [Fact]
    public async Task GetCurrentUserFailsForDeactivatedAccount()
    {
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);
        user.IsActive = false;

        var result = await _sender.Send(new GetCurrentUserQuery(user.Id));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task StaffChangeTheInitialPasswordWithoutAnEmailCode()
    {
        // Ví dụ Giáo vụ đặt lại mật khẩu về mã: giảng viên đổi mật khẩu lần đầu không cần OTP (PDR-055).
        var lecturer = _users.Add("GV0001", "binh@truong.edu.vn", "GV0001", UserRole.Lecturer, mustChange: true);

        var send = await _sender.Send(new SendActivationCodeCommand(lecturer.Id, lecturer.SecurityStamp));
        var changed = await ChangePassword(lecturer, "GV0001", "MatKhauMoi1", "");

        Assert.Equal(SendActivationCodeStatus.NotRequired, send.Status);
        Assert.True(changed.Success);
        Assert.False(lecturer.MustChangePassword);
        Assert.Empty(_emails.Sent);
    }

    [Fact]
    public async Task StudentsNeedTheEmailCodeToChangeTheirPassword()
    {
        var student = _users.Add("22520001", "an.nv@truong.edu.vn", "22520001", UserRole.Student, mustChange: false);

        var result = await ChangePassword(student, "22520001", "MatKhauMoi1", "");

        Assert.False(result.Success);
        Assert.Equal("hash:22520001", student.PasswordHash);
    }

    [Fact]
    public async Task UsedCodeCannotChangeThePasswordTwice()
    {
        var student = _users.Add("22520001", "an.nv@truong.edu.vn", "22520001", UserRole.Student, mustChange: false);
        await _sender.Send(new SendActivationCodeCommand(student.Id, student.SecurityStamp));
        Assert.True((await ChangePassword(student, "22520001", "MatKhauMoi1", Code)).Success);

        var second = await ChangePassword(student, "MatKhauMoi1", "MatKhauMoi2", Code);

        Assert.False(second.Success);
        Assert.Equal("hash:MatKhauMoi1", student.PasswordHash);
    }

    [Fact]
    public async Task StudentsNeverUseTheInitialPasswordFlow()
    {
        var student = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(student.Id, student.SecurityStamp));

        var result = await _sender.Send(new ChangeInitialPasswordCommand(student.Id, student.SecurityStamp,
            new ChangeInitialPasswordDto { CurrentPassword = "22520001", NewPassword = "MatKhauMoi1", ActivationCode = Code }));

        Assert.False(result.Success);
        Assert.Equal("hash:22520001", student.PasswordHash);
    }

    private User NewStudentWithInitialPassword() =>
        _users.Add("22520001", "an.nv@truong.edu.vn", "22520001", UserRole.Student, mustChange: true);

    [Fact]
    public async Task StalePendingSessionCannotResendOrActivate()
    {
        var user = NewStudentWithInitialPassword();
        await _sender.Send(new SendActivationCodeCommand(user.Id, user.SecurityStamp));
        var oldStamp = user.SecurityStamp;
        user.SecurityStamp = "rotated";
        _clock.Advance(TimeSpan.FromSeconds(60));

        var resend = await _sender.Send(new SendActivationCodeCommand(user.Id, oldStamp));
        var activation = await _sender.Send(new ChangeInitialPasswordCommand(user.Id, oldStamp,
            new ChangeInitialPasswordDto { CurrentPassword = "22520001", NewPassword = "newpassword1", ActivationCode = Code }));

        Assert.NotEqual(SendActivationCodeStatus.Sent, resend.Status);
        Assert.False(activation.Success);
        Assert.True(user.MustChangePassword);
        Assert.Equal("hash:22520001", user.PasswordHash);
        Assert.Single(_emails.Sent);
    }

    [Fact]
    public async Task StaleSessionCannotChangeNormalPassword()
    {
        var user = _users.Add("22520001", "an.nv@truong.edu.vn", "matkhau123", UserRole.Student, mustChange: false);
        var result = await _sender.Send(new ChangePasswordCommand(user.Id, "stale",
            new ChangePasswordDto { CurrentPassword = "matkhau123", NewPassword = "newpassword1" }));
        Assert.False(result.Success);
        Assert.Equal("hash:matkhau123", user.PasswordHash);
    }

    private Task<Backend.Application.Common.ApiResponse<AuthenticatedSession>> ChangePassword(
        User user, string current, string newPassword, string code) =>
        // Sinh viên đổi mật khẩu tự nguyện kèm OTP (PDR-083); giảng viên, Giáo vụ đổi lần đầu không cần mã.
        user.Role == UserRole.Student
            ? _sender.Send(new ChangePasswordCommand(user.Id, user.SecurityStamp,
                new ChangePasswordDto { CurrentPassword = current, NewPassword = newPassword, ActivationCode = code }))
            : _sender.Send(new ChangeInitialPasswordCommand(user.Id, user.SecurityStamp,
                new ChangeInitialPasswordDto { CurrentPassword = current, NewPassword = newPassword, ActivationCode = code }));

    private sealed class FakeTokenIssuer : IAccessTokenIssuer
    {
        public IssuedAccessToken Issue(User user) => new($"token-for-{user.Id}", DateTime.UtcNow.AddHours(1));
    }
}

internal sealed class InMemoryUserRepository : IUserRepository
{
    private readonly Dictionary<Guid, User> _users = [];
    private readonly SemaphoreSlim _userLock = new(1);

    public User Add(string code, string email, string password, UserRole role, bool mustChange, Func<string, string>? hash = null)
    {
        var user = new User
        {
            UserCode = code,
            FullName = $"Người dùng {code}",
            Email = User.NormalizeEmail(email),
            PasswordHash = (hash ?? (p => $"hash:{p}"))(password),
            Role = role,
            MustChangePassword = mustChange
        };
        lock (_users) _users.Add(user.Id, user);
        return user;
    }

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_users) return Task.FromResult(_users.GetValueOrDefault(id));
    }

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        lock (_users) return Task.FromResult(_users.Values.FirstOrDefault(u => u.Email == normalizedEmail));
    }

    public async Task<T> WithLockedUserAsync<T>(Guid id, Func<User?, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        await _userLock.WaitAsync(cancellationToken);
        try
        {
            return await operation(await GetByIdAsync(id, cancellationToken));
        }
        finally
        {
            _userLock.Release();
        }
    }

    public Task<IReadOnlySet<string>> GetExistingUserCodesAsync(IReadOnlyCollection<string> userCodes, CancellationToken cancellationToken = default)
    {
        lock (_users) return Task.FromResult<IReadOnlySet<string>>(_users.Values.Select(u => u.UserCode).Where(userCodes.Contains).ToHashSet());
    }

    public Task<IReadOnlySet<string>> GetExistingEmailsAsync(IReadOnlyCollection<string> normalizedEmails, CancellationToken cancellationToken = default)
    {
        lock (_users) return Task.FromResult<IReadOnlySet<string>>(_users.Values.Select(u => u.Email).Where(normalizedEmails.Contains).ToHashSet());
    }

    public Task AddRangeAsync(IReadOnlyCollection<User> users, IReadOnlyCollection<UserAuditEntry> audits, CancellationToken cancellationToken = default)
    {
        lock (_users)
        {
            if (users.Any(n => _users.Values.Any(u => u.UserCode == n.UserCode || u.Email == n.Email)))
                throw new DuplicateUserException();
            foreach (var user in users) _users.Add(user.Id, user);
            Audits.AddRange(audits);
        }
        return Task.CompletedTask;
    }

    public IReadOnlyList<User> All()
    {
        lock (_users) return _users.Values.ToList();
    }

    public Task UpdateAsync(User user, CancellationToken cancellationToken = default) => Task.CompletedTask;

    // Mô phỏng bảng nghiệp vụ tham chiếu tới tài khoản (chưa có trong schema thật).
    public HashSet<Guid> WithRelatedData { get; } = [];
    public List<UserAuditEntry> Audits { get; } = [];

    public Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default)
    {
        lock (_users) return Task.FromResult<IReadOnlyList<User>>(_users.Values.OrderBy(u => u.UserCode).ToList());
    }

    public Task<IReadOnlySet<Guid>> GetUserIdsWithRelatedDataAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        lock (_users) return Task.FromResult<IReadOnlySet<Guid>>(userIds.Where(id => WithRelatedData.Contains(id)
            || Audits.Any(a => a.ActorUserId == id || (a.TargetUserId == id && a.Action != UserAuditActions.Created))).ToHashSet());
    }

    public Task AddAsync(User user, UserAuditEntry audit, CancellationToken cancellationToken = default)
    {
        lock (_users)
        {
            if (_users.Values.Any(u => u.UserCode == user.UserCode || u.Email == user.Email))
                throw new DuplicateUserException();
            _users.Add(user.Id, user);
            Audits.Add(audit);
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(User user, UserAuditEntry audit, CancellationToken cancellationToken = default)
    {
        lock (_users)
        {
            if (_users.Values.Any(u => u.Id != user.Id && u.Email == user.Email))
                throw new DuplicateUserException();
            Audits.Add(audit);
        }
        return Task.CompletedTask;
    }

    public Task DeleteAsync(User user, UserAuditEntry audit, CancellationToken cancellationToken = default)
    {
        lock (_users)
        {
            _users.Remove(user.Id);
            Audits.Add(audit);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserAuditEntry>> GetAuditAsync(Guid targetUserId, CancellationToken cancellationToken = default)
    {
        // Đảo thứ tự ghi trước khi sắp xếp ổn định để các mục cùng thời điểm vẫn mới nhất trước.
        lock (_users)
            return Task.FromResult<IReadOnlyList<UserAuditEntry>>(Audits.Where(a => a.TargetUserId == targetUserId)
                .Reverse().OrderByDescending(a => a.CreatedAt).ToList());
    }

    public Task<IReadOnlyDictionary<Guid, string>> GetFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        lock (_users)
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(userIds.Distinct()
                .Where(_users.ContainsKey).ToDictionary(id => id, id => _users[id].FullName));
    }
}

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => $"hash:{password}";
    public bool Verify(string password, string hash) => hash == $"hash:{password}";
}

internal sealed class CapturingEmailSender : IEmailSender
{
    public sealed record Message(string To, string Subject, string Text);

    public List<Message> Sent { get; } = [];
    public bool FailNext { get; set; }

    public Task SendAsync(string to, string subject, string text, CancellationToken cancellationToken = default)
    {
        if (FailNext)
        {
            FailNext = false;
            throw new InvalidOperationException("SMTP unavailable");
        }
        lock (Sent) Sent.Add(new Message(to, subject, text));
        return Task.CompletedTask;
    }
}

internal sealed class FixedCodeGenerator(string code) : IActivationCodeGenerator
{
    public string NewCode() => code;
}

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
    public void Set(DateTimeOffset now) => _now = now;
    // Công bố danh sách đề tài chỉ sau hết hạn "GV gửi đề tài" (PDR-048); các đợt mẫu có hạn này là 06/09/2026.
    public void PassSubmissionDeadline()
    {
        var after = new DateTimeOffset(2026, 9, 7, 3, 0, 0, TimeSpan.Zero);
        if (_now < after) _now = after;
    }
}
