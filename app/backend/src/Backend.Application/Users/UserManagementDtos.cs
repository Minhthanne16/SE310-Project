using System.Text.Json;

namespace Backend.Application.Users;

// Một dòng trong màn Quản lý người dùng của Giáo vụ.
public class UserDto
{
    public Guid Id { get; set; }
    public string UserCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    // Student | Lecturer | AcademicAffairs
    public string Role { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string? ClassName { get; set; }
    public string? Department { get; set; }
    public string? AcademicTitle { get; set; }
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    // Có bản ghi nghiệp vụ tham chiếu: chỉ được vô hiệu hóa, không xóa.
    public bool HasData { get; set; }
    // Chỉ có trong phản hồi tạo/đặt lại mật khẩu ngẫu nhiên, hiện một lần cho Giáo vụ (PDR-088); không lưu dạng rõ.
    public string? InitialPassword { get; set; }
}

public class CreateUserDto : IUserProfileInput
{
    public string UserCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string? ClassName { get; set; }
    public string? Department { get; set; }
    public string? AcademicTitle { get; set; }
    // Bắt buộc với giảng viên, giáo vụ (dùng ngay, không OTP); sinh viên để trống (mật khẩu ban đầu là MSSV). PDR-055.
    public string? Password { get; set; }
}

// Mã người dùng và vai trò không đổi sau khi tạo (BUSINESS_RULES), nên không có ở đây.
public class UpdateUserDto : IUserProfileInput
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string? ClassName { get; set; }
    public string? Department { get; set; }
    public string? AcademicTitle { get; set; }
}

public class UserStatusDto
{
    public bool IsActive { get; set; }
}

public class ResetUserPasswordDto
{
    // null: hệ thống sinh mật khẩu ngẫu nhiên, trả một lần (PDR-088).
    public string? NewPassword { get; set; }
}

public class DeleteUserResultDto
{
    // deleted; referenced accounts return 409 without changing status (PDR-082).
    public string Result { get; set; } = string.Empty;
}

// Data của phản hồi 409 để form biết ô nào bị trùng.
public class DuplicateUserFieldDto
{
    // userCode | email
    public string Field { get; set; } = string.Empty;
}

// Một mục lịch sử thao tác trên tài khoản (màn Sửa người dùng).
public class UserAuditEntryDto
{
    public Guid Id { get; set; }
    // Created | Updated | Disabled | Reactivated | PasswordReset | PasswordChanged | PasswordResetByLink | Deleted
    public string Action { get; set; } = string.Empty;
    public Guid ActorUserId { get; set; }
    // null khi tài khoản thực hiện đã bị xóa.
    public string? ActorName { get; set; }
    // Nguyên JSON đã lưu, ví dụ {"fullName":{"from":"A","to":"B"}}; không chứa mật khẩu.
    public JsonElement? Details { get; set; }
    public DateTime CreatedAt { get; set; }
}
