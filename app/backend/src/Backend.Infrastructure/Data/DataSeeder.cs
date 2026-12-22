using Backend.Application.Common.Security;
using Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Infrastructure.Data;

public static class DataSeeder
{
    // Triển khai thật: database mới chưa có ai đăng nhập được. Tạo đúng một Giáo vụ đầu tiên từ cấu hình
    // (Bootstrap__StaffCode/FullName/Email/Password) khi chưa có Giáo vụ nào; dùng ngay mật khẩu đã đặt, không bắt đổi.
    // Lặp lại khi khởi động không tạo thêm; sau khi có Giáo vụ nên xóa các biến này.
    public static async Task<bool> EnsureInitialStaffAsync(IServiceProvider serviceProvider,
        string code, string fullName, string email, string password)
    {
        if (!Backend.Application.Auth.PasswordPolicy.IsAcceptable(password, code))
            throw new InvalidOperationException(
                $"Bootstrap__StaffPassword phải dài {Backend.Application.Auth.PasswordPolicy.MinLength}-{Backend.Application.Auth.PasswordPolicy.MaxLength} ký tự, có chữ và số, khác mã người dùng.");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (await context.Users.AnyAsync(u => u.Role == UserRole.AcademicAffairs)) return false;
        context.Users.Add(new User
        {
            UserCode = code.Trim(),
            FullName = fullName.Trim(),
            Email = User.NormalizeEmail(email),
            PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(password),
            Role = UserRole.AcademicAffairs,
            MustChangePassword = false
        });
        await context.SaveChangesAsync();
        return true;
    }

    // Chỉ dùng cho database phát triển local. Các tài khoản mẫu được kích hoạt sẵn
    // để có thể đăng nhập trực tiếp khi phát triển mà không phụ thuộc email/OTP.
    public static async Task SeedDevelopmentUsersAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        User Create(string code, string fullName, string email, UserRole role) => new()
        {
            UserCode = code,
            FullName = fullName,
            Email = User.NormalizeEmail(email),
            PasswordHash = hasher.Hash(code),
            Role = role,
            MustChangePassword = false
        };

        var student = Create("22520001", "Nguyễn Văn An", "sv.22520001@qlkltn.local", UserRole.Student);
        student.ClassName = "KTPM2022";
        var lecturer = Create("GV0001", "Trần Thị Bình", "gv.0001@qlkltn.local", UserRole.Lecturer);
        lecturer.Department = "Công nghệ phần mềm";
        var developmentUsers = new[]
        {
            student,
            lecturer,
            Create("GVU0001", "Lê Văn Cường", "giaovu.0001@qlkltn.local", UserRole.AcademicAffairs)
        };

        var existingDevelopmentUsers = await context.Users.Where(user =>
            (user.UserCode == "22520001" && user.Email == "sv.22520001@qlkltn.local" && user.Role == UserRole.Student) ||
            (user.UserCode == "GV0001" && user.Email == "gv.0001@qlkltn.local" && user.Role == UserRole.Lecturer) ||
            (user.UserCode == "GVU0001" && user.Email == "giaovu.0001@qlkltn.local" && user.Role == UserRole.AcademicAffairs))
            .ToListAsync();

        foreach (var developmentUser in existingDevelopmentUsers)
        {
            if (developmentUser.MustChangePassword)
                developmentUser.SecurityStamp = Guid.NewGuid().ToString("N");

            developmentUser.MustChangePassword = false;
            developmentUser.ClearActivationCode();
        }

        var existingUsers = await context.Users
            .AsNoTracking()
            .Select(user => new { user.UserCode, user.Email })
            .ToListAsync();
        var userCodes = existingUsers.Select(user => user.UserCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var emails = existingUsers.Select(user => User.NormalizeEmail(user.Email)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var user in developmentUsers)
        {
            if (userCodes.Contains(user.UserCode) || emails.Contains(user.Email)) continue;

            context.Users.Add(user);
            userCodes.Add(user.UserCode);
            emails.Add(user.Email);
        }

        if (context.ChangeTracker.HasChanges()) await context.SaveChangesAsync();
    }
}
