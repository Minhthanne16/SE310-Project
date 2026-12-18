using System.Text.Json;
using Backend.Application;
using Backend.Application.Auth;
using Backend.Application.Common.Security;
using Backend.Application.Users;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

public sealed class UserManagementTests
{
    private readonly InMemoryUserRepository _users = new();
    private readonly ISender _sender;
    private readonly User _staff;

    public UserManagementTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddSingleton<IUserRepository>(_users);
        services.AddSingleton<IPasswordHasher, FakePasswordHasher>();
        _sender = services.BuildServiceProvider().GetRequiredService<ISender>();
        _staff = _users.Add("GVU0001", "giaovu@truong.edu.vn", "matkhau123", UserRole.AcademicAffairs, mustChange: false);
    }

    private static CreateUserDto NewStudent(string code = "22520001", string email = "an.nv@truong.edu.vn") => new()
    {
        UserCode = code,
        FullName = "Nguyễn Văn An",
        Email = email,
        Role = "Student",
        DateOfBirth = new DateOnly(2004, 3, 12),
        ClassName = "KTPM2022"
    };

    private Task<UserCommandResult<UserDto>> Create(CreateUserDto dto) => _sender.Send(new CreateUserCommand(_staff.Id, dto));

    private static UpdateUserDto EditOf(UserDto user) => new()
    {
        FullName = user.FullName,
        Email = user.Email,
        DateOfBirth = user.DateOfBirth,
        ClassName = user.ClassName,
        Department = user.Department,
        AcademicTitle = user.AcademicTitle
    };

    [Fact]
    public async Task CreateMakesAnAccountWithAOneTimeRandomPassword()
    {
        var result = await Create(new CreateUserDto
        {
            UserCode = " 22520001 ", FullName = " Nguyễn Văn An ", Email = " An.NV@Truong.edu.vn ", Role = "Student",
            ClassName = "KTPM2022", Department = "Không thuộc sinh viên"
        });

        Assert.Equal(UserCommandStatus.Created, result.Status);
        var dto = result.Response.Data!;
        Assert.Equal("22520001", dto.UserCode);
        Assert.Equal("Nguyễn Văn An", dto.FullName);
        Assert.Equal("an.nv@truong.edu.vn", dto.Email);
        Assert.True(dto.IsActive);
        Assert.False(dto.MustChangePassword);
        Assert.False(dto.HasData);
        // Trường không thuộc vai trò bị bỏ.
        Assert.Null(dto.Department);
        var saved = _users.All().Single(u => u.Id == dto.Id);
        // PDR-088: mật khẩu ngẫu nhiên trả một lần, không phải mã sinh viên; có chữ và số, đạt chính sách.
        Assert.NotNull(dto.InitialPassword);
        Assert.Equal($"hash:{dto.InitialPassword}", saved.PasswordHash);
        Assert.NotEqual("22520001", dto.InitialPassword);
        Assert.InRange(dto.InitialPassword!.Length, PasswordPolicy.MinLength, PasswordPolicy.MaxLength);
        Assert.True(PasswordPolicy.HasLetterAndDigit(dto.InitialPassword));
        var audit = Assert.Single(_users.Audits);
        Assert.Equal(UserAuditActions.Created, audit.Action);
        Assert.Equal(_staff.Id, audit.ActorUserId);
        Assert.Equal(dto.Id, audit.TargetUserId);
    }

    [Theory]
    [InlineData("", "Nguyễn Văn An", "an@truong.edu.vn", "Student", "Nhập mã người dùng.")]
    [InlineData("ma co dau cach", "Nguyễn Văn An", "an@truong.edu.vn", "Student", "Mã người dùng chỉ gồm")]
    [InlineData("22520001", "  ", "an@truong.edu.vn", "Student", "Nhập họ tên.")]
    [InlineData("22520001", "Nguyễn Văn An", "khong-phai-email", "Student", "Email không hợp lệ.")]
    [InlineData("22520001", "Nguyễn Văn An", "an@truong.edu.vn", "Admin", "Vai trò phải là")]
    [InlineData("22520001", "Nguyễn Văn An", "an@truong.edu.vn", "1", "Vai trò phải là")]
    public async Task CreateRejectsInvalidFields(string code, string name, string email, string role, string expected)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Create(new CreateUserDto
        {
            UserCode = code, FullName = name, Email = email, Role = role, ClassName = "KTPM2022"
        }));

        Assert.Contains(ex.Errors, e => e.ErrorMessage.StartsWith(expected));
        Assert.Single(_users.All());
    }

    [Theory]
    [InlineData("Student", null, "Nhập lớp của sinh viên.")]
    [InlineData("Lecturer", "KTPM2022", "Nhập bộ môn của giảng viên.")]
    public async Task CreateRequiresTheRoleSpecificField(string role, string? className, string expected)
    {
        var result = await Create(new CreateUserDto
        {
            UserCode = "X01", FullName = "Người Mới", Email = "moi@truong.edu.vn", Role = role, ClassName = className,
            Password = role == "Student" ? null : "matkhau123"
        });

        Assert.Equal(UserCommandStatus.Rejected, result.Status);
        Assert.Contains(expected, result.Response.Errors!);
    }

    [Fact]
    public async Task CreateReportsWhichFieldIsDuplicated()
    {
        await Create(NewStudent());

        var sameCode = await Create(NewStudent(email: "khac@truong.edu.vn"));
        var sameEmail = await Create(NewStudent(code: "22520002", email: "AN.NV@truong.edu.vn"));

        Assert.Equal((UserCommandStatus.Duplicate, UserFields.UserCode), (sameCode.Status, sameCode.DuplicateField));
        Assert.Equal((UserCommandStatus.Duplicate, UserFields.Email), (sameEmail.Status, sameEmail.DuplicateField));
        Assert.Equal(2, _users.All().Count);
    }

    [Fact]
    public async Task UpdateKeepsCodeAndRoleAndRecordsBeforeAndAfter()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var edit = EditOf(created);
        edit.FullName = "Nguyễn Văn Ân";
        edit.Email = "AN.MOI@truong.edu.vn";

        var result = await _sender.Send(new UpdateUserCommand(_staff.Id, created.Id, edit));

        Assert.Equal(UserCommandStatus.Ok, result.Status);
        Assert.Equal("Nguyễn Văn Ân", result.Response.Data!.FullName);
        Assert.Equal("an.moi@truong.edu.vn", result.Response.Data.Email);
        Assert.Equal("22520001", result.Response.Data.UserCode);
        Assert.Equal("Student", result.Response.Data.Role);
        var audit = _users.Audits.Last();
        Assert.Equal(UserAuditActions.Updated, audit.Action);
        var details = JsonDocument.Parse(audit.Details!).RootElement;
        Assert.Equal("Nguyễn Văn An", details.GetProperty("fullName").GetProperty("from").GetString());
        Assert.Equal("Nguyễn Văn Ân", details.GetProperty("fullName").GetProperty("to").GetString());
        Assert.Equal("an.moi@truong.edu.vn", details.GetProperty("email").GetProperty("to").GetString());
        Assert.False(details.TryGetProperty("className", out _));
    }

    [Fact]
    public async Task EmailChangeInvalidatesActivationAndSessionsButEquivalentEmailDoesNot()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var user = _users.All().Single(u => u.Id == created.Id);
        var stamp = user.SecurityStamp;
        user.ActivationCodeHash = "hash:123456";
        user.ActivationCodeSentAt = DateTime.UtcNow;
        user.ActivationCodeExpiresAt = user.ActivationCodeSentAt.Value.AddMinutes(10);
        user.ActivationCodeFailedAttempts = 2;
        var edit = EditOf(created);
        edit.Email = created.Email.ToUpperInvariant();
        edit.FullName = "Updated Name";
        Assert.Equal(UserCommandStatus.Ok, (await _sender.Send(new UpdateUserCommand(_staff.Id, user.Id, edit))).Status);
        Assert.Equal(stamp, user.SecurityStamp);
        Assert.Equal("hash:123456", user.ActivationCodeHash);
        edit.Email = "changed@example.test";
        Assert.Equal(UserCommandStatus.Ok, (await _sender.Send(new UpdateUserCommand(_staff.Id, user.Id, edit))).Status);
        Assert.NotEqual(stamp, user.SecurityStamp);
        Assert.Null(user.ActivationCodeHash);
        Assert.Null(user.ActivationCodeExpiresAt);
        Assert.Null(user.ActivationCodeSentAt);
        Assert.Equal(0, user.ActivationCodeFailedAttempts);
        Assert.False(user.MustChangePassword);
    }

    [Fact]
    public async Task UpdateWithoutChangesWritesNoHistory()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var before = _users.Audits.Count;

        var result = await _sender.Send(new UpdateUserCommand(_staff.Id, created.Id, EditOf(created)));

        Assert.Equal(UserCommandStatus.Ok, result.Status);
        Assert.Equal(before, _users.Audits.Count);
    }

    [Fact]
    public async Task UpdateRejectsAnEmailUsedByAnotherAccountAndUnknownIds()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var edit = EditOf(created);
        edit.Email = "GIAOVU@truong.edu.vn";

        var duplicate = await _sender.Send(new UpdateUserCommand(_staff.Id, created.Id, edit));
        var missing = await _sender.Send(new UpdateUserCommand(_staff.Id, Guid.NewGuid(), EditOf(created)));

        Assert.Equal((UserCommandStatus.Duplicate, UserFields.Email), (duplicate.Status, duplicate.DuplicateField));
        Assert.Equal(UserCommandStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task DisablingRotatesTheSecurityStampAndReactivatingKeepsThePassword()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var user = _users.All().Single(u => u.Id == created.Id);
        var stamp = user.SecurityStamp;
        var passwordHash = user.PasswordHash;

        var disabled = await _sender.Send(new SetUserStatusCommand(_staff.Id, created.Id, false));
        Assert.False(disabled.Response.Data!.IsActive);
        Assert.NotEqual(stamp, user.SecurityStamp);

        var reactivated = await _sender.Send(new SetUserStatusCommand(_staff.Id, created.Id, true));
        Assert.True(reactivated.Response.Data!.IsActive);
        Assert.Equal(passwordHash, user.PasswordHash);
        Assert.Equal([UserAuditActions.Created, UserAuditActions.Disabled, UserAuditActions.Reactivated],
            _users.Audits.Select(a => a.Action));
    }

    [Fact]
    public async Task StaffCannotDisableOrDeleteThemselves()
    {
        var disable = await _sender.Send(new SetUserStatusCommand(_staff.Id, _staff.Id, false));
        var delete = await _sender.Send(new DeleteUserCommand(_staff.Id, _staff.Id));

        Assert.Equal(UserCommandStatus.Rejected, disable.Status);
        Assert.Equal(UserCommandStatus.Rejected, delete.Status);
        Assert.True(_staff.IsActive);
        Assert.Contains(_users.All(), u => u.Id == _staff.Id);
    }

    [Fact]
    public async Task DeleteRemovesAnAccountWithoutReferencesAndKeepsItsDeletionAudit()
    {
        var free = (await Create(NewStudent())).Response.Data!;

        var deleted = await _sender.Send(new DeleteUserCommand(_staff.Id, free.Id));

        Assert.Equal(UserCommandStatus.Ok, deleted.Status);
        Assert.Equal(DeleteUserHandler.Deleted, deleted.Response.Data!.Result);
        Assert.DoesNotContain(_users.All(), u => u.Id == free.Id);
        var audit = Assert.Single(_users.Audits, a => a.Action == UserAuditActions.Deleted);
        Assert.Equal((free.Id, _staff.Id, UserAuditActions.Deleted), (audit.TargetUserId, audit.ActorUserId, audit.Action));
        Assert.Equal(UserCommandStatus.NotFound,
            (await _sender.Send(new DeleteUserCommand(_staff.Id, free.Id))).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteRejectsReferencedAccountsWithoutChangingStatusSessionsOrAudit(bool active)
    {
        var user = _users.Add("22520002", "binh@truong.edu.vn", "password1", UserRole.Student, mustChange: false);
        user.IsActive = active;
        _users.WithRelatedData.Add(user.Id);
        var stamp = user.SecurityStamp;
        var updatedAt = user.UpdatedAt;

        var result = await _sender.Send(new DeleteUserCommand(_staff.Id, user.Id));

        Assert.False(result.Response.Success);
        Assert.Equal(UserCommandStatus.Conflict, result.Status);
        Assert.Null(result.Response.Data);
        Assert.Contains("Vô hiệu hóa", result.Response.Message);
        Assert.Same(user, _users.All().Single(u => u.Id == user.Id));
        Assert.Equal(active, user.IsActive);
        Assert.Equal(stamp, user.SecurityStamp);
        Assert.Equal(updatedAt, user.UpdatedAt);
        Assert.Empty(_users.Audits);
    }

    [Fact]
    public async Task ResetToRandomPasswordEndsOpenSessionsWithoutForcingAStudentToChange()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var user = _users.All().Single(u => u.Id == created.Id);
        user.PasswordHash = "hash:matkhaurieng1";
        user.MustChangePassword = false;
        user.ActivationCodeHash = "hash:123456";
        var stamp = user.SecurityStamp;

        var result = await _sender.Send(new ResetUserPasswordCommand(_staff.Id, created.Id, null));

        Assert.Equal(UserCommandStatus.Ok, result.Status);
        Assert.NotNull(result.Response.Data!.InitialPassword);
        Assert.Equal($"hash:{result.Response.Data.InitialPassword}", user.PasswordHash);
        Assert.False(user.MustChangePassword); // sinh viên vào thẳng bằng mật khẩu mới (PDR-083)
        Assert.Null(user.ActivationCodeHash);
        Assert.NotEqual(stamp, user.SecurityStamp);
        var audit = _users.Audits.Last();
        Assert.Equal(UserAuditActions.PasswordReset, audit.Action);
        Assert.DoesNotContain("matkhau", audit.Details!);
    }

    [Fact]
    public async Task ResetOfALecturerStillForcesAPasswordChange()
    {
        var lecturer = _users.Add("GV0201", "gv0201@truong.edu.vn", "matkhau123", UserRole.Lecturer, mustChange: false);

        var result = await _sender.Send(new ResetUserPasswordCommand(_staff.Id, lecturer.Id, null));

        Assert.Equal(UserCommandStatus.Ok, result.Status);
        Assert.True(lecturer.MustChangePassword);
    }

    [Fact]
    public async Task ResetToACustomPasswordFollowsThePasswordRules()
    {
        // Mã có cả chữ và số để "trùng mã" qua được quy tắc mật khẩu và tới bước kiểm tra riêng.
        var created = (await Create(NewStudent("sv123456"))).Response.Data!;
        var user = _users.All().Single(u => u.Id == created.Id);

        await Assert.ThrowsAsync<ValidationException>(() =>
            _sender.Send(new ResetUserPasswordCommand(_staff.Id, created.Id, "chiconchu")));
        var sameAsCode = await _sender.Send(new ResetUserPasswordCommand(_staff.Id, created.Id, "sv123456"));
        var custom = await _sender.Send(new ResetUserPasswordCommand(_staff.Id, created.Id, "matkhau123"));

        Assert.Equal(UserCommandStatus.Rejected, sameAsCode.Status);
        Assert.Equal(UserCommandStatus.Ok, custom.Status);
        Assert.Equal("hash:matkhau123", user.PasswordHash);
        Assert.False(user.MustChangePassword);
        Assert.DoesNotContain(_users.Audits, a => a.Details?.Contains("matkhau123") == true);
    }

    [Fact]
    public async Task HistoryListsEntriesNewestFirstWithTheActorName()
    {
        var created = (await Create(NewStudent())).Response.Data!;
        var edit = EditOf(created);
        edit.FullName = "Nguyễn Văn Ân";
        await _sender.Send(new UpdateUserCommand(_staff.Id, created.Id, edit));
        await _sender.Send(new SetUserStatusCommand(_staff.Id, created.Id, false));

        var history = await _sender.Send(new GetUserAuditQuery(created.Id));

        Assert.True(history.Success);
        Assert.Equal(
            [UserAuditActions.Disabled, UserAuditActions.Updated, UserAuditActions.Created],
            history.Data!.Select(e => e.Action));
        Assert.All(history.Data!, e => Assert.Equal(_staff.FullName, e.ActorName));
        var update = history.Data![1].Details!.Value;
        Assert.Equal("Nguyễn Văn An", update.GetProperty("fullName").GetProperty("from").GetString());
        Assert.Equal("Nguyễn Văn Ân", update.GetProperty("fullName").GetProperty("to").GetString());
    }

    [Fact]
    public async Task HistoryOfAnAccountWithoutEntriesIsEmpty()
    {
        var history = await _sender.Send(new GetUserAuditQuery(Guid.NewGuid()));
        Assert.True(history.Success);
        Assert.Empty(history.Data!);
    }

    [Fact]
    public async Task StaffAccountsUseThePasswordSetByAcademicAffairsAndNeedNoActivation()
    {
        var result = await Create(new CreateUserDto
        {
            UserCode = "GV0101", FullName = "Phạm Văn Tuấn", Email = "tuan@truong.edu.vn", Role = "Lecturer",
            Department = "CNPM", Password = "MatKhauGv1"
        });

        Assert.Equal(UserCommandStatus.Created, result.Status);
        Assert.False(result.Response.Data!.MustChangePassword);
        var user = _users.All().Single(u => u.UserCode == "GV0101");
        Assert.Equal("hash:MatKhauGv1", user.PasswordHash);
        Assert.DoesNotContain(_users.Audits, a => a.Details?.Contains("MatKhauGv1") == true);
    }

    [Theory]
    [InlineData("AcademicAffairs", null, "Nhập mật khẩu cho giảng viên/giáo vụ.")]
    [InlineData("Lecturer", "ngan1", "Mật khẩu tối thiểu 8 ký tự.")]
    [InlineData("AcademicAffairs", "chiconchu", "Mật khẩu phải có cả chữ và số.")]
    [InlineData("Lecturer", "gv0102ab", "Mật khẩu phải khác mã người dùng.")]
    [InlineData("Student", "matkhau123", "Không đặt mật khẩu cho sinh viên; mật khẩu ban đầu là MSSV.")]
    public async Task PasswordRulesDependOnTheRole(string role, string? password, string expected)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Create(new CreateUserDto
        {
            UserCode = "gv0102ab", FullName = "Người Mới", Email = "moi@truong.edu.vn", Role = role,
            ClassName = "KTPM2022", Department = "CNPM", Password = password
        }));
        Assert.Contains(expected, ex.Errors.Select(e => e.ErrorMessage));
    }
}
