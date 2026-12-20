using System.Collections.Concurrent;
using Backend.Application.Common;
using Backend.Application.Common.Email;
using Backend.Application.Common.Security;
using Backend.Application.Profiles;
using Backend.Application.Users;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Backend.Application.Auth;

public record LoginCommand(LoginDto Credentials, string Source = "unknown") : IRequest<ApiResponse<AuthenticatedSession>>;
public record ChangeInitialPasswordCommand(Guid UserId, string? SecurityStamp, ChangeInitialPasswordDto Passwords) : IRequest<ApiResponse<AuthenticatedSession>>;
public record ChangePasswordCommand(Guid UserId, string? SecurityStamp, ChangePasswordDto Passwords) : IRequest<ApiResponse<AuthenticatedSession>>;
public record GetCurrentUserQuery(Guid UserId) : IRequest<ApiResponse<CurrentUserDto>>;
public record SendActivationCodeCommand(Guid UserId, string? SecurityStamp) : IRequest<SendActivationCodeResult>;

public enum SendActivationCodeStatus { Sent, NotRequired, TooSoon, DeliveryFailed }
public sealed record SendActivationCodeResult(SendActivationCodeStatus Status, ApiResponse<ActivationCodeSentDto> Response);

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Credentials.Email).NotEmpty().WithMessage("Nhập email để đăng nhập.").MaximumLength(256);
        RuleFor(x => x.Credentials.Password).NotEmpty().WithMessage("Nhập mật khẩu để đăng nhập.").MaximumLength(128);
    }
}

public sealed class ChangeInitialPasswordValidator : AbstractValidator<ChangeInitialPasswordCommand>
{
    public ChangeInitialPasswordValidator()
    {
        RuleFor(x => x.Passwords.CurrentPassword).NotEmpty().WithMessage("Nhập mật khẩu hiện tại.");
        RuleFor(x => x.Passwords.NewPassword)
            .MinimumLength(8).WithMessage("Mật khẩu mới tối thiểu 8 ký tự.")
            .MaximumLength(64).WithMessage("Mật khẩu mới tối đa 64 ký tự.")
            .Matches("[a-zA-Z]").WithMessage("Mật khẩu mới phải có chữ.")
            .Matches("[0-9]").WithMessage("Mật khẩu mới phải có số.")
            .NotEqual(x => x.Passwords.CurrentPassword).WithMessage("Mật khẩu mới phải khác mật khẩu hiện tại.");
        // Chỉ sinh viên gửi mã (PDR-055); handler kiểm tra mã theo vai trò.
        RuleFor(x => x.Passwords.ActivationCode)
            .Matches("^[0-9]{6}$").WithMessage("Mã xác thực gồm 6 chữ số.")
            .When(x => !string.IsNullOrEmpty(x.Passwords.ActivationCode));
    }
}

public sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.Passwords.CurrentPassword).NotEmpty().WithMessage("Nhập mật khẩu hiện tại.");
        RuleFor(x => x.Passwords.NewPassword)
            .NotEmpty().WithMessage("Nhập mật khẩu mới.")
            .MinimumLength(8).WithMessage("Mật khẩu mới tối thiểu 8 ký tự.")
            .MaximumLength(64).WithMessage("Mật khẩu mới tối đa 64 ký tự.")
            .Matches("[a-zA-Z]").WithMessage("Mật khẩu mới phải có chữ.")
            .Matches("[0-9]").WithMessage("Mật khẩu mới phải có số.")
            .NotEqual(x => x.Passwords.CurrentPassword).WithMessage("Mật khẩu mới phải khác mật khẩu hiện tại.");
        RuleFor(x => x.Passwords.ActivationCode)
            .Matches("^[0-9]{6}$").WithMessage("Mã xác thực gồm 6 chữ số.")
            .When(x => !string.IsNullOrEmpty(x.Passwords.ActivationCode));
    }
}

internal static class UserMapping
{
    public static CurrentUserDto ToCurrentUserDto(this User user) => new()
    {
        Id = user.Id,
        UserCode = user.UserCode,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role.ToString(),
        MustChangePassword = user.PasswordChangeRequired,
        AvatarUrl = AvatarPolicy.UrlFor(user.AvatarObjectKey)
    };
}

public sealed class LoginHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    IAccessTokenIssuer tokens,
    TimeProvider clock,
    ILoginThrottle throttle)
    : IRequestHandler<LoginCommand, ApiResponse<AuthenticatedSession>>
{
    // Thiết kế màn Đăng nhập: một dòng lỗi chung, không nói ô nào sai.
    public const string InvalidCredentialsMessage = "Email hoặc mật khẩu không đúng. Kiểm tra lại hoặc dùng Quên mật khẩu.";
    public const string LegacyInitialPasswordMessage = "Mật khẩu ban đầu (MSSV) không còn dùng được. Bấm Quên mật khẩu để nhận link đặt lại qua email, hoặc liên hệ Giáo vụ.";
    // PDR-082 (A05): phản hồi trung tính khi vượt ngưỡng thử đăng nhập (429).
    public const string TooManyAttemptsMessage = "Bạn đã thử đăng nhập quá nhiều lần. Vui lòng thử lại sau 15 phút.";

    // Hash giả theo từng loại hasher: hash của BCrypt không verify được bằng hasher khác.
    private static readonly ConcurrentDictionary<Type, string> s_dummyHashes = new();

    public async Task<ApiResponse<AuthenticatedSession>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = User.NormalizeEmail(request.Credentials.Email);
        var now = clock.GetUtcNow().UtcDateTime;
        if (!throttle.TryBeginAttempt(normalizedEmail, request.Source, now, out var attemptId))
            return ApiResponse<AuthenticatedSession>.Fail(TooManyAttemptsMessage);
        bool? succeeded = null;
        try
        {
            var user = await users.GetByEmailAsync(normalizedEmail, cancellationToken);
            if (user is null)
            {
                // Vẫn băm để thời gian phản hồi không tiết lộ email có tồn tại hay không.
                var dummyHash = s_dummyHashes.GetOrAdd(hasher.GetType(), _ => hasher.Hash(Guid.NewGuid().ToString()));
                hasher.Verify(request.Credentials.Password, dummyHash);
                succeeded = false;
                return ApiResponse<AuthenticatedSession>.Fail(InvalidCredentialsMessage);
            }

            if (!hasher.Verify(request.Credentials.Password, user.PasswordHash) || !user.IsActive)
            {
                succeeded = false;
                return ApiResponse<AuthenticatedSession>.Fail(InvalidCredentialsMessage);
            }

            // Sinh viên nhập trước PDR-083 còn cờ cũ và mật khẩu ban đầu là MSSV (công khai): không cho vào thẳng.
            // Mật khẩu mới không được trùng mã nên điều kiện này hết đúng ngay khi họ đặt lại mật khẩu.
            if (user is { Role: UserRole.Student, MustChangePassword: true }
                && PasswordPolicy.SameAsUserCode(request.Credentials.Password, user.UserCode))
            {
                succeeded = false;
                return ApiResponse<AuthenticatedSession>.Fail(LegacyInitialPasswordMessage);
            }

            user.LastLoginAt = now;
            await users.UpdateAsync(user, cancellationToken);
            var message = user.PasswordChangeRequired ? "Cần đổi mật khẩu trước khi vào hệ thống" : "Đăng nhập thành công";
            var response = ApiResponse<AuthenticatedSession>.Ok(new AuthenticatedSession(user.ToCurrentUserDto(), tokens.Issue(user)), message);
            succeeded = true;
            return response;
        }
        finally
        {
            throttle.CompleteAttempt(attemptId, succeeded);
        }
    }
}

public sealed class SendActivationCodeHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    IActivationCodeGenerator generator,
    IEmailSender email,
    TimeProvider clock,
    ILogger<SendActivationCodeHandler> logger)
    : IRequestHandler<SendActivationCodeCommand, SendActivationCodeResult>
{
    public async Task<SendActivationCodeResult> Handle(SendActivationCodeCommand request, CancellationToken cancellationToken)
    {
        User? recipient = null;
        var code = string.Empty;
        var result = await users.WithLockedUserAsync(request.UserId, async user =>
        {
            if (user is not { IsActive: true } || user.SecurityStamp != request.SecurityStamp || !PasswordPolicy.UsesActivationCode(user.Role))
                return Fail(SendActivationCodeStatus.NotRequired, "Tài khoản không cần xác nhận đổi mật khẩu bằng mã xác thực");
            if (string.IsNullOrWhiteSpace(user.Email))
                return Fail(SendActivationCodeStatus.NotRequired, "Tài khoản chưa có Gmail để nhận mã xác thực. Liên hệ Giáo vụ để cập nhật.");

            var now = clock.GetUtcNow().UtcDateTime;
            if (user.ActivationCodeSentAt is { } sentAt && now < sentAt + ActivationCodePolicy.ResendCooldown)
            {
                var wait = (int)Math.Ceiling((sentAt + ActivationCodePolicy.ResendCooldown - now).TotalSeconds);
                return Fail(SendActivationCodeStatus.TooSoon, $"Vui lòng đợi {wait} giây trước khi gửi lại mã");
            }

            code = generator.NewCode();
            user.ActivationCodeHash = hasher.Hash(code);
            user.ActivationCodeExpiresAt = now + ActivationCodePolicy.Lifetime;
            user.ActivationCodeSentAt = now;
            user.ActivationCodeFailedAttempts = 0;
            await users.UpdateAsync(user, cancellationToken);
            recipient = user;
            return new SendActivationCodeResult(SendActivationCodeStatus.Sent, ApiResponse<ActivationCodeSentDto>.Ok(
                new ActivationCodeSentDto
                {
                    ExpiresAt = user.ActivationCodeExpiresAt.Value,
                    ResendAvailableAt = now + ActivationCodePolicy.ResendCooldown
                },
                $"Đã gửi mã xác thực tới {user.Email}"));
        }, cancellationToken);

        if (recipient is not { } sentUser) return result;
        var codeHash = sentUser.ActivationCodeHash;
        var stamp = sentUser.SecurityStamp;

        try
        {
            await email.SendAsync(sentUser.Email, "[QLKLTN] Mã xác thực đổi mật khẩu",
                $"""
                Xin chào {sentUser.FullName},

                Mã xác thực đổi mật khẩu tài khoản QLKLTN của bạn là: {code}

                Mã có hiệu lực {ActivationCodePolicy.Lifetime.TotalMinutes:0} phút và chỉ dùng một lần. Nhập mã này cùng mật khẩu mới ở hộp thoại Đổi mật khẩu.
                Nếu bạn không yêu cầu đổi mật khẩu, hãy bỏ qua email này và báo cho Giáo vụ.
                """, cancellationToken);
        }
        catch (Exception ex)
        {
            // SMTP exceptions (including inner exceptions) may contain the code or credentials.
            logger.LogError("Failed to send activation code to user {UserId} ({ExceptionType}, SMTP status {SmtpStatus})",
                sentUser.Id, ex.GetType().Name, (ex as System.Net.Mail.SmtpException)?.StatusCode);
            await users.WithLockedUserAsync(sentUser.Id, async current =>
            {
                // A late delivery failure must not invalidate a replacement code.
                if (current is not null && current.ActivationCodeHash == codeHash && current.SecurityStamp == stamp)
                {
                    current.ClearActivationCode();
                    await users.UpdateAsync(current, CancellationToken.None);
                }
                return true;
            }, CancellationToken.None);
            return Fail(SendActivationCodeStatus.DeliveryFailed, "Không gửi được email. Thử lại sau hoặc liên hệ Giáo vụ.");
        }

        return result;
    }

    private static SendActivationCodeResult Fail(SendActivationCodeStatus status, string message) =>
        new(status, ApiResponse<ActivationCodeSentDto>.Fail(message));
}

public sealed class ChangeInitialPasswordHandler(IUserRepository users, IPasswordHasher hasher, IAccessTokenIssuer tokens, TimeProvider clock)
    : IRequestHandler<ChangeInitialPasswordCommand, ApiResponse<AuthenticatedSession>>
{
    public Task<ApiResponse<AuthenticatedSession>> Handle(ChangeInitialPasswordCommand request, CancellationToken cancellationToken) =>
        users.WithLockedUserAsync(request.UserId, async user =>
    {
        if (user is null || !user.IsActive || user.SecurityStamp != request.SecurityStamp)
            return ApiResponse<AuthenticatedSession>.Fail("Tài khoản không tồn tại hoặc đã bị vô hiệu hóa");
        // Sinh viên không bao giờ qua bước này (PDR-083).
        if (!user.PasswordChangeRequired)
            return ApiResponse<AuthenticatedSession>.Fail("Tài khoản không cần đổi mật khẩu lần đầu");
        if (!hasher.Verify(request.Passwords.CurrentPassword, user.PasswordHash))
            return ApiResponse<AuthenticatedSession>.Fail("Mật khẩu hiện tại không đúng");
        if (request.Passwords.NewPassword == user.UserCode)
            return ApiResponse<AuthenticatedSession>.Fail("Mật khẩu mới phải khác mật khẩu ban đầu (mã người dùng)");

        var now = clock.GetUtcNow().UtcDateTime;
        user.PasswordHash = hasher.Hash(request.Passwords.NewPassword);
        user.MustChangePassword = false;
        user.ClearActivationCode();
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.UpdatedAt = now;
        await users.UpdateAsync(user, cancellationToken);

        return ApiResponse<AuthenticatedSession>.Ok(new AuthenticatedSession(user.ToCurrentUserDto(), tokens.Issue(user)), "Đã đổi mật khẩu");
    }, cancellationToken);
}

// Đổi mật khẩu thông thường ở Hồ sơ: xoay SecurityStamp để mọi token cũ hết hiệu lực,
// phiên hiện tại nhận cookie mới (PDR-002). Sinh viên kèm OTP email (PDR-083).
public sealed class ChangePasswordHandler(IUserRepository users, IPasswordHasher hasher, IAccessTokenIssuer tokens, TimeProvider clock)
    : IRequestHandler<ChangePasswordCommand, ApiResponse<AuthenticatedSession>>
{
    public Task<ApiResponse<AuthenticatedSession>> Handle(ChangePasswordCommand request, CancellationToken cancellationToken) =>
        users.WithLockedUserAsync(request.UserId, async user =>
    {
        if (user is null || !user.IsActive || user.SecurityStamp != request.SecurityStamp)
            return ApiResponse<AuthenticatedSession>.Fail("Tài khoản không tồn tại hoặc đã bị vô hiệu hóa");
        if (user.PasswordChangeRequired)
            return ApiResponse<AuthenticatedSession>.Fail("Tài khoản cần đổi mật khẩu lần đầu");
        if (!hasher.Verify(request.Passwords.CurrentPassword!, user.PasswordHash))
            return ApiResponse<AuthenticatedSession>.Fail("Mật khẩu hiện tại không đúng.");
        if (request.Passwords.NewPassword == user.UserCode)
            return ApiResponse<AuthenticatedSession>.Fail("Mật khẩu mới phải khác mã người dùng.");

        var now = clock.GetUtcNow().UtcDateTime;
        // Sinh viên xác nhận lần đổi bằng OTP gửi tới email tài khoản (PDR-083); giảng viên, Giáo vụ không cần.
        if (PasswordPolicy.UsesActivationCode(user.Role))
        {
            if (user.ActivationCodeHash is null || user.ActivationCodeExpiresAt is not { } expiresAt || now > expiresAt)
                return ApiResponse<AuthenticatedSession>.Fail("Mã xác thực đã hết hạn hoặc chưa được gửi. Hãy bấm Gửi mã.");
            if (!hasher.Verify(request.Passwords.ActivationCode ?? string.Empty, user.ActivationCodeHash))
            {
                user.ActivationCodeFailedAttempts++;
                var exhausted = user.ActivationCodeFailedAttempts >= ActivationCodePolicy.MaxFailedAttempts;
                if (exhausted)
                {
                    user.ActivationCodeHash = null;
                    user.ActivationCodeExpiresAt = null;
                }
                await users.UpdateAsync(user, cancellationToken);
                return ApiResponse<AuthenticatedSession>.Fail(exhausted
                    ? "Nhập sai mã quá số lần cho phép. Hãy bấm Gửi lại mã để nhận mã mới."
                    : "Mã xác thực không đúng");
            }
            user.ClearActivationCode();
        }

        user.PasswordHash = hasher.Hash(request.Passwords.NewPassword!);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.UpdatedAt = now;
        await users.UpdateAsync(user, user.Audit(user.Id, UserAuditActions.PasswordChanged, now), cancellationToken);

        return ApiResponse<AuthenticatedSession>.Ok(new AuthenticatedSession(user.ToCurrentUserDto(), tokens.Issue(user)), "Đã đổi mật khẩu");
    }, cancellationToken);
}

public sealed class GetCurrentUserHandler(IUserRepository users)
    : IRequestHandler<GetCurrentUserQuery, ApiResponse<CurrentUserDto>>
{
    public async Task<ApiResponse<CurrentUserDto>> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(request.UserId, cancellationToken);
        return user is { IsActive: true }
            ? ApiResponse<CurrentUserDto>.Ok(user.ToCurrentUserDto())
            : ApiResponse<CurrentUserDto>.Fail("Tài khoản không tồn tại hoặc đã bị vô hiệu hóa");
    }
}
