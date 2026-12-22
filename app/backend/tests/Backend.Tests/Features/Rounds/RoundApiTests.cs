using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Rounds;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Backend.Tests;

// Hợp đồng HTTP của /api/rounds: quyền, mã trạng thái và dạng JSON mà frontend
// (types/round.ts, features/rounds/services/roundService.ts) đang dùng.
public sealed class RoundApiTests : IClassFixture<RoundApiTests.Factory>
{
    private const string CookieName = "qlkltn_access";
    private readonly Factory _factory;

    public RoundApiTests(Factory factory) => _factory = factory;

    // Xem danh sách mở cho cả ba vai trò (GV/SV chỉ thấy đợt mình tham gia); thao tác ghi chỉ Giáo vụ.
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized)]
    [InlineData(UserRole.Student, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Lecturer, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.AcademicAffairs, HttpStatusCode.OK, HttpStatusCode.BadRequest)]
    public async Task ReadIsOpenToAllRolesWritesOnlyToAcademicAffairs(UserRole? role, HttpStatusCode read, HttpStatusCode write)
    {
        var cookie = role is { } r ? await LoginAs(r) : null;

        var list = await Send(HttpMethod.Get, "/api/rounds", cookie);
        var create = await Send(HttpMethod.Post, "/api/rounds", cookie, new { name = "", program = "", periodLabel = "" });

        Assert.Equal(read, list.StatusCode);
        Assert.Equal(read == HttpStatusCode.OK, (await ReadJson(list)).GetProperty("success").GetBoolean());
        Assert.Equal(write, create.StatusCode);
    }

    // B08: gia hạn đăng ký chỉ dành cho Giáo vụ; vai trò khác nhận 403 dạng ApiResponse.
    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Lecturer)]
    public async Task OnlyAcademicAffairsCanExtendRegistration(UserRole role)
    {
        var cookie = await LoginAs(role);

        var response = await Send(HttpMethod.Post, $"/api/rounds/{Guid.NewGuid()}/extend-registration", cookie,
            new { newEndDate = "2026-09-14", reason = "Lỡ công bố" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False((await ReadJson(response)).GetProperty("success").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Post, $"/api/rounds/{Guid.NewGuid()}/extend-registration", null,
            new { newEndDate = "2026-09-14", reason = "x" })).StatusCode);
    }

    [Fact]
    public async Task AcademicAffairsExtendsRegistrationOverTheApi()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var created = await Send(HttpMethod.Post, "/api/rounds", cookie, new { name = $"Đợt {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "HK1" });
        var id = (await ReadJson(created)).GetProperty("data").GetProperty("id").GetGuid();
        var milestones = RoundWorkflowTests.Dated().Milestones;
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", cookie, new { milestones })).StatusCode);

        var ok = await Send(HttpMethod.Post, $"/api/rounds/{id}/extend-registration", cookie, new { newEndDate = "2026-09-14", reason = "Lỡ công bố" });
        var same = await Send(HttpMethod.Post, $"/api/rounds/{id}/extend-registration", cookie, new { newEndDate = "2026-09-14", reason = "Lỡ công bố" });
        var noReason = await Send(HttpMethod.Post, $"/api/rounds/{id}/extend-registration", cookie, new { newEndDate = "2026-09-15", reason = "" });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var registration = (await ReadJson(ok)).GetProperty("data").GetProperty("milestones").EnumerateArray()
            .Single(m => m.GetProperty("key").GetString() == "topicRegistration");
        Assert.Equal("2026-09-14", registration.GetProperty("endDate").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        Assert.False((await ReadJson(same)).GetProperty("success").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
    }

    // PDR-091: không bật DEMO_MODE thì endpoint đặt mốc hiện tại trả 404; bật thì chạy tới handler (đợt Nháp → 409).
    [Fact]
    public async Task DemoJumpOnlyExistsWhenDemoModeIsOn()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var created = await Send(HttpMethod.Post, "/api/rounds", cookie, new { name = $"Đợt {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "HK1" });
        var id = (await ReadJson(created)).GetProperty("data").GetProperty("id").GetGuid();
        var url = $"/api/rounds/{id}/demo/current-milestone";

        var off = await Send(HttpMethod.Post, url, cookie, new { key = "outline" });
        Assert.Equal(HttpStatusCode.NotFound, off.StatusCode);
        Assert.False((await ReadJson(off)).GetProperty("success").GetBoolean());

        using var demo = _factory.WithWebHostBuilder(b => b.UseSetting("DEMO_MODE", "true"))
            .CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(new { key = "outline" }) };
        request.Headers.Add("Cookie", $"{CookieName}={cookie}");
        Assert.Equal(HttpStatusCode.Conflict, (await demo.SendAsync(request)).StatusCode);
    }

    [Theory]
    [InlineData(0, 1, 2, 2, true)]
    [InlineData(100, 100, 100, 100, true)]
    [InlineData(1.5, 1.5, 2.5, 2.5, false)]
    [InlineData(-1, 1, 2, 2, false)]
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(101, 1, 2, 2, false)]
    [InlineData(1, -1, 2, 2, false)]
    [InlineData(1, 1, 2.5, 2, false)]
    [InlineData(1, 1, 2, 101, false)]
    [InlineData(999999999999, 1, 2, 2, false)]
    [MemberData(nameof(ExtremeGradingWeights))]
    public async Task GradingWeightsFollowIntegerDomainThroughHttp(
        decimal chair, decimal secretary, decimal supervisor, decimal reviewer, bool valid)
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        const string program = "Văn bằng 1";
        var created = await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name = $"Đợt A09 {Guid.NewGuid():N}", program, periodLabel = "K2026" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var original = (await ReadJson(created)).GetProperty("data");
        var id = original.GetProperty("id").GetGuid();
        var defaultsPath = $"/api/rounds/defaults/{Uri.EscapeDataString(program)}";
        var defaultsBefore = (await ReadJson(await Send(HttpMethod.Get, defaultsPath, cookie))).GetProperty("data").GetRawText();

        var response = await Send(HttpMethod.Put, $"/api/rounds/{id}/grading", cookie, new
        {
            weightChair = chair, weightSecretary = secretary, weightSupervisor = supervisor, weightReviewer = reviewer,
            deviationThreshold = 1.5m, saveAsProgramDefault = !valid
        });
        Assert.Equal(valid ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal(valid, body.GetProperty("success").GetBoolean());
        var persisted = (await ReadJson(await Send(HttpMethod.Get, $"/api/rounds/{id}", cookie))).GetProperty("data").GetProperty("grading");
        if (valid)
        {
            Assert.Equal((chair, secretary, supervisor, reviewer),
                (persisted.GetProperty("weightChair").GetDecimal(), persisted.GetProperty("weightSecretary").GetDecimal(),
                 persisted.GetProperty("weightSupervisor").GetDecimal(), persisted.GetProperty("weightReviewer").GetDecimal()));
        }
        else
        {
            Assert.NotEmpty(body.GetProperty("errors").EnumerateArray());
        }
        var expectedGrading = valid ? body.GetProperty("data").GetProperty("grading") : original.GetProperty("grading");
        foreach (var field in expectedGrading.EnumerateObject())
            Assert.Equal(field.Value.GetDecimal(), persisted.GetProperty(field.Name).GetDecimal());
        Assert.Equal(defaultsBefore,
            (await ReadJson(await Send(HttpMethod.Get, defaultsPath, cookie))).GetProperty("data").GetRawText());
    }

    public static TheoryData<decimal, decimal, decimal, decimal, bool> ExtremeGradingWeights => new()
    {
        { decimal.MaxValue, decimal.MaxValue, decimal.MaxValue, decimal.MaxValue, false },
        { decimal.MinValue, decimal.MinValue, decimal.MinValue, decimal.MinValue, false }
    };

    [Fact]
    public async Task LecturerLoadIsSavedPerDraftRoundAndValidated()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var name = $"Đợt tải {Guid.NewGuid().ToString("N")[..8]}";
        var created = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", cookie, new { name, program = "Văn bằng 1", periodLabel = "K1" }));
        var id = created.GetProperty("data").GetProperty("id").GetGuid();
        Assert.Equal(10, created.GetProperty("data").GetProperty("lecturerLoadMax").GetInt32());

        var saved = await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1", lecturerLoadMin = 2, lecturerLoadMax = 5 });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var data = (await ReadJson(saved)).GetProperty("data");
        Assert.Equal(2, data.GetProperty("lecturerLoadMin").GetInt32());
        Assert.Equal(5, data.GetProperty("lecturerLoadMax").GetInt32());

        // Không gửi hai trường thì giữ nguyên mức.
        var kept = (await ReadJson(await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie, new { name, program = "Văn bằng 1", periodLabel = "K2" }))).GetProperty("data");
        Assert.Equal(5, kept.GetProperty("lecturerLoadMax").GetInt32());

        var swapped = await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1", lecturerLoadMin = 6, lecturerLoadMax = 5 });
        Assert.Equal(HttpStatusCode.BadRequest, swapped.StatusCode);
        Assert.Contains("Số đề tài tối thiểu không được lớn hơn tối đa.",
            (await ReadJson(swapped)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1", lecturerLoadMin = -1, lecturerLoadMax = 0 })).StatusCode);

        // Sao chép đợt lấy luôn mức đề tài.
        var copy = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name = $"{name} sao chép", program = "Văn bằng 1", periodLabel = "K3", copyFromId = id }));
        Assert.Equal(2, copy.GetProperty("data").GetProperty("lecturerLoadMin").GetInt32());
    }

    // B04 (PDR-084 mục 3): cấu hình số sinh viên tối đa chỉ cho 1–2; từ chối > 2 theo ApiResponse.
    [Fact]
    public async Task MaxGroupSizeAllowsOneAndTwoAndRejectsAboveTwoOverHttp()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var name = $"Đợt nhóm {Guid.NewGuid().ToString("N")[..8]}";
        var created = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1" }));
        var id = created.GetProperty("data").GetProperty("id").GetGuid();
        Assert.Equal(2, created.GetProperty("data").GetProperty("maxGroupSize").GetInt32());

        var one = await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1", maxGroupSize = 1 });
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.Equal(1, (await ReadJson(one)).GetProperty("data").GetProperty("maxGroupSize").GetInt32());

        var two = await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1", maxGroupSize = 2 });
        Assert.Equal(HttpStatusCode.OK, two.StatusCode);
        Assert.Equal(2, (await ReadJson(two)).GetProperty("data").GetProperty("maxGroupSize").GetInt32());

        var three = await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie,
            new { name, program = "Văn bằng 1", periodLabel = "K1", maxGroupSize = 3, saveGroupSizeAsProgramDefault = true });
        Assert.Equal(HttpStatusCode.BadRequest, three.StatusCode);
        var errJson = await ReadJson(three);
        Assert.False(errJson.GetProperty("success").GetBoolean());
        Assert.Contains("Số sinh viên tối đa mỗi nhóm từ 1 đến 2.",
            errJson.GetProperty("errors").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task RoundLifecycleFollowsTheContract()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var name = $"Đợt {suffix}";
        var lecturerCode = $"CB{suffix}";
        var studentCode = $"SV{suffix}";
        await _factory.SeedUser(UserRole.Lecturer, lecturerCode, "Nguyễn Thị Hương", "Công nghệ phần mềm");
        var studentId = await _factory.SeedUser(UserRole.Student, studentCode, "Nguyễn Văn An", "KTPM2022");

        // Tạo đợt: 201 và JSON đúng tên trường của frontend.
        var created = await Send(HttpMethod.Post, "/api/rounds", cookie, new { name = $"  {name}  ", program = "Văn bằng 1", periodLabel = "HK1 2026–2027" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var data = (await ReadJson(created)).GetProperty("data");
        var id = data.GetProperty("id").GetGuid();
        Assert.Equal(name, data.GetProperty("name").GetString());
        Assert.Equal("Nháp", data.GetProperty("status").GetString());
        Assert.Equal("Văn bằng 1", data.GetProperty("program").GetString());
        Assert.Equal("HK1 2026–2027", data.GetProperty("periodLabel").GetString());
        var milestones = data.GetProperty("milestones");
        Assert.Equal(9, milestones.GetArrayLength());
        Assert.Equal("topicSubmission", milestones[0].GetProperty("key").GetString());
        Assert.Equal("GV gửi đề tài", milestones[0].GetProperty("name").GetString());
        Assert.Equal("", milestones[0].GetProperty("startDate").GetString());
        Assert.Equal("", milestones[0].GetProperty("endDate").GetString());
        Assert.Equal("Tất cả", milestones[0].GetProperty("notifyAudience").GetString());
        Assert.Equal(JsonValueKind.Null, milestones[0].GetProperty("allowLate").ValueKind);
        Assert.True(milestones[2].GetProperty("allowLate").GetBoolean());
        Assert.Equal("finalize", milestones[8].GetProperty("key").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("topicsPublishedAt").ValueKind);
        Assert.Equal(0, data.GetProperty("lecturerIds").GetArrayLength());
        Assert.Equal(0, data.GetProperty("lockedStudentIds").GetArrayLength());
        var summary = data.GetProperty("topicSummary");
        Assert.Equal(0, summary.GetProperty("total").GetInt32());
        Assert.Equal(0, summary.GetProperty("pendingResultCount").GetInt32());
        Assert.Equal(0, summary.GetProperty("byStatus").GetProperty("Chưa đăng ký").GetInt32());
        // Đủ 12 trạng thái đề tài của PDR-049, trùng TOPIC_STATUSES ở frontend.
        Assert.Equal(12, summary.GetProperty("byStatus").EnumerateObject().Count());

        // Lỗi: 400 thiếu thông tin, 409 trùng tên, 404 thiếu đợt nguồn / đợt không có.
        var invalid = await Send(HttpMethod.Post, "/api/rounds", cookie, new { name = " ", program = "", periodLabel = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(["Nhập tên đợt.", "Chọn chương trình.", "Nhập học kỳ hoặc khóa."],
            (await ReadJson(invalid)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()));
        var duplicate = await Send(HttpMethod.Post, "/api/rounds", cookie, new { name = name.ToUpperInvariant(), program = "Thạc sĩ", periodLabel = "K1" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("Tên đợt đã tồn tại. Đặt tên khác.", (await ReadJson(duplicate)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name = $"{name} sao chép", program = "Thạc sĩ", periodLabel = "K1", copyFromId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/rounds/{Guid.NewGuid()}", cookie)).StatusCode);

        // Danh sách có lọc.
        var list = await Send(HttpMethod.Get, $"/api/rounds?status={Uri.EscapeDataString("Nháp")}&program={Uri.EscapeDataString("Văn bằng 1")}&search={suffix}", cookie);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(id, Assert.Single((await ReadJson(list)).GetProperty("data").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Get, "/api/rounds?status=abc", cookie)).StatusCode);

        // Mốc: 400 khi sai thứ tự, 200 khi hợp lệ; mở đợt trước đó thiếu ngày thì 409.
        var open = await Send(HttpMethod.Post, $"/api/rounds/{id}/open", cookie);
        Assert.Equal(HttpStatusCode.Conflict, open.StatusCode);
        var openJson = await ReadJson(open);
        Assert.Equal("Cần nhập đủ 3 mốc đầu (Gửi đề tài, Đăng ký, Đề cương) trước khi mở đợt.", openJson.GetProperty("message").GetString());
        Assert.Equal(3, openJson.GetProperty("errors").GetArrayLength());

        var badMilestones = await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", cookie, new { milestones = Milestones(m => m[1].endDate = "2000-01-01") });
        Assert.Equal(HttpStatusCode.BadRequest, badMilestones.StatusCode);
        Assert.Contains((await ReadJson(badMilestones)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()),
            e => e!.StartsWith("Công bố đề tài · SV đăng ký: Ngày kết thúc phải sau"));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", cookie, new { milestones = Milestones(m => m[0].key = "khac") })).StatusCode);

        var saved = await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", cookie, new { milestones = Milestones(m => m[0].notifyAudience = "Giảng viên") });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedMilestones = (await ReadJson(saved)).GetProperty("data").GetProperty("milestones");
        Assert.Equal("2026-09-01", savedMilestones[0].GetProperty("startDate").GetString());
        Assert.Equal("Giảng viên", savedMilestones[0].GetProperty("notifyAudience").GetString());

        // Người tham gia: danh sách chung, ứng viên, kiểm tra, thêm.
        var people = await Send(HttpMethod.Get, "/api/rounds/people/students", cookie);
        Assert.Contains((await ReadJson(people)).GetProperty("data").EnumerateArray(),
            p => p.GetProperty("code").GetString() == studentCode && p.GetProperty("unit").GetString() == "KTPM2022");
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Get, "/api/rounds/people/teachers", cookie)).StatusCode);
        var candidates = await Send(HttpMethod.Get, $"/api/rounds/{id}/students/candidates", cookie);
        var candidate = (await ReadJson(candidates)).GetProperty("data").EnumerateArray().Single(c => c.GetProperty("code").GetString() == studentCode);
        Assert.False(candidate.TryGetProperty("blockedReason", out _));

        var check = await Send(HttpMethod.Post, $"/api/rounds/{id}/students/check", cookie, new { codes = new[] { studentCode, studentCode.ToLowerInvariant(), "KHONGCO" } });
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        var checks = (await ReadJson(check)).GetProperty("data");
        Assert.Equal(2, checks.GetArrayLength());
        Assert.Equal("valid", checks[0].GetProperty("status").GetString());
        Assert.Equal(studentId, checks[0].GetProperty("participant").GetProperty("id").GetGuid());
        Assert.Equal("notFound", checks[1].GetProperty("status").GetString());
        Assert.False(checks[1].TryGetProperty("participant", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/api/rounds/{id}/students/check", cookie,
            new { codes = Enumerable.Range(0, 501).Select(i => $"C{i}").ToArray() })).StatusCode);

        var add = await Send(HttpMethod.Post, $"/api/rounds/{id}/students", cookie, new { codes = new[] { studentCode } });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var addData = (await ReadJson(add)).GetProperty("data");
        Assert.Equal(1, addData.GetProperty("added").GetInt32());
        Assert.Equal("Nguyễn Văn An", addData.GetProperty("results")[0].GetProperty("participant").GetProperty("name").GetString());
        Assert.Equal($"{studentCode.ToLowerInvariant()}@example.com", addData.GetProperty("results")[0].GetProperty("participant").GetProperty("email").GetString());
        Assert.Equal("Đang hoạt động", addData.GetProperty("results")[0].GetProperty("participant").GetProperty("accountStatus").GetString());
        Assert.Equal(studentId, addData.GetProperty("round").GetProperty("studentIds")[0].GetGuid());
        Assert.Equal("valid", addData.GetProperty("results")[0].GetProperty("status").GetString());
        var addLecturer = await Send(HttpMethod.Post, $"/api/rounds/{id}/lecturers", cookie, new { codes = new[] { lecturerCode } });
        Assert.Equal(1, (await ReadJson(addLecturer)).GetProperty("data").GetProperty("round").GetProperty("lecturerIds").GetArrayLength());

        // Sửa thông tin khi Nháp, rồi mở đợt.
        var update = await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie, new { name = $"{name} sửa", program = "Thạc sĩ", periodLabel = "K2" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal("Thạc sĩ", (await ReadJson(update)).GetProperty("data").GetProperty("program").GetString());

        var opened = await Send(HttpMethod.Post, $"/api/rounds/{id}/open", cookie);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal("Đang diễn ra", (await ReadJson(opened)).GetProperty("data").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/api/rounds/{id}/open", cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/api/rounds/{id}", cookie, new { name = name, program = "Thạc sĩ", periodLabel = "K2" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/api/rounds/{id}", cookie)).StatusCode);

        // Gỡ người tham gia, kết thúc đợt, sau đó đợt không còn sửa được.
        var removed = await Send(HttpMethod.Delete, $"/api/rounds/{id}/students/{studentId}", cookie);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(0, (await ReadJson(removed)).GetProperty("data").GetProperty("studentIds").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/api/rounds/{id}/students/{studentId}", cookie)).StatusCode);

        var finished = await Send(HttpMethod.Post, $"/api/rounds/{id}/finish", cookie);
        Assert.Equal("Đã kết thúc", (await ReadJson(finished)).GetProperty("data").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/api/rounds/{id}/finish", cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", cookie, new { milestones = Milestones() })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/api/rounds/{id}/students", cookie, new { codes = new[] { studentCode } })).StatusCode);

        // Xóa: đợt Nháp mới xóa được và trả 200 kèm JSON.
        var draftId = (await ReadJson(await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name = $"{name} nháp", program = "Văn bằng 2", periodLabel = "K3" }))).GetProperty("data").GetProperty("id").GetGuid();
        var deleted = await Send(HttpMethod.Delete, $"/api/rounds/{draftId}", cookie);
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.True((await ReadJson(deleted)).GetProperty("data").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/rounds/{draftId}", cookie)).StatusCode);
    }

    // Đợt Đang diễn ra có mốc đăng ký kết thúc registrationEnd (các mốc khác nối tiếp, vẫn đúng thứ tự).
    private async Task<Guid> CreateRunningRound(string cookie, DateOnly registrationEnd)
    {
        var created = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name = $"Đợt công bố {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "K1" }));
        var id = created.GetProperty("data").GetProperty("id").GetGuid();
        var anchor = registrationEnd.AddDays(-10);
        var milestones = Milestones(m =>
        {
            for (var i = 0; i < m.Count; i++)
            {
                m[i].startDate = anchor.AddDays(i * 2).ToString("yyyy-MM-dd");
                m[i].endDate = anchor.AddDays(i * 2 + 1).ToString("yyyy-MM-dd");
            }
            m[1].startDate = registrationEnd.AddDays(-1).ToString("yyyy-MM-dd");
            m[1].endDate = registrationEnd.ToString("yyyy-MM-dd");
            // Các mốc sau bắt đầu sau mốc đăng ký để giữ thứ tự thời gian.
            for (var i = 2; i < m.Count; i++)
            {
                m[i].startDate = registrationEnd.AddDays(i).ToString("yyyy-MM-dd");
                m[i].endDate = registrationEnd.AddDays(i + 1).ToString("yyyy-MM-dd");
            }
        });
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", cookie, new { milestones })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{id}/open", cookie)).StatusCode);
        return id;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

    [Fact]
    public async Task PublishTopicsPersistsTimeAndIsIrreversible()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        // Mốc "GV gửi đề tài" đã qua (mốc 0 kết thúc trước hôm nay) vẫn không chặn; đăng ký còn hạn đến hôm nay.
        var id = await CreateRunningRound(cookie, Today);
        // Công bố cần ít nhất một đề tài trong đợt.
        await _factory.SeedTopic(id);

        var published = await Send(HttpMethod.Post, $"/api/rounds/{id}/topics/publish", cookie);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        var data = (await ReadJson(published)).GetProperty("data");
        Assert.Equal(JsonValueKind.String, data.GetProperty("topicsPublishedAt").ValueKind);
        Assert.True(DateTime.TryParse(data.GetProperty("topicsPublishedAt").GetString(), out _));

        // Lưu bền: đọc lại vẫn thấy; công bố lần hai bị chặn.
        var again = await ReadJson(await Send(HttpMethod.Get, $"/api/rounds/{id}", cookie));
        Assert.Equal(JsonValueKind.String, again.GetProperty("data").GetProperty("topicsPublishedAt").ValueKind);
        var second = await Send(HttpMethod.Post, $"/api/rounds/{id}/topics/publish", cookie);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("Danh sách đề tài của đợt đã được công bố.", (await ReadJson(second)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task PublishTopicsRequiresRunningRound()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var draft = (await ReadJson(await Send(HttpMethod.Post, "/api/rounds", cookie,
            new { name = $"Đợt nháp {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "K1" }))).GetProperty("data").GetProperty("id").GetGuid();

        var response = await Send(HttpMethod.Post, $"/api/rounds/{draft}/topics/publish", cookie);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Chỉ công bố được danh sách đề tài của đợt đang diễn ra.", (await ReadJson(response)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/rounds/{Guid.NewGuid()}/topics/publish", cookie)).StatusCode);
    }

    [Fact]
    public async Task PublishTopicsIsBlockedAfterRegistrationEnded()
    {
        var cookie = await LoginAs(UserRole.AcademicAffairs);
        var end = Today.AddDays(-1);
        var id = await CreateRunningRound(cookie, end);

        var response = await Send(HttpMethod.Post, $"/api/rounds/{id}/topics/publish", cookie);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains($"hết ngày {end:dd/MM/yyyy}", (await ReadJson(response)).GetProperty("message").GetString());
        var round = await ReadJson(await Send(HttpMethod.Get, $"/api/rounds/{id}", cookie));
        Assert.Equal(JsonValueKind.Null, round.GetProperty("data").GetProperty("topicsPublishedAt").ValueKind);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(UserRole.Student, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Lecturer, HttpStatusCode.Forbidden)]
    public async Task PublishTopicsIsForAcademicAffairsOnly(UserRole? role, HttpStatusCode expected)
    {
        var cookie = role is { } r ? await LoginAs(r) : null;

        var response = await Send(HttpMethod.Post, $"/api/rounds/{Guid.NewGuid()}/topics/publish", cookie);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(UserRole.Student, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Lecturer, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.AcademicAffairs, HttpStatusCode.NotFound)]
    public async Task ManualRemindersAreForAcademicAffairsOnly(UserRole? role, HttpStatusCode expected)
    {
        var cookie = role is { } r ? await LoginAs(r) : null;

        foreach (var kind in new[] { "unassigned-students", "lecturers-below-min" })
        {
            var response = await Send(HttpMethod.Post, $"/api/rounds/{Guid.NewGuid()}/reminders/{kind}", cookie);

            Assert.Equal(expected, response.StatusCode);
            Assert.False((await ReadJson(response)).GetProperty("success").GetBoolean());
        }
    }

    // Chín mốc nối tiếp, mỗi mốc 5 ngày, cách nhau 7 ngày từ 2026-09-01.
    private static List<MilestoneBody> Milestones(Action<List<MilestoneBody>>? tweak = null)
    {
        string[] keys = ["topicSubmission", "topicRegistration", "outline", "midterm", "final", "reviewSchedule", "defenseSchedule", "grading", "finalize"];
        var start = new DateOnly(2026, 9, 1);
        var list = keys.Select((key, i) => new MilestoneBody
        {
            key = key,
            startDate = start.AddDays(i * 7).ToString("yyyy-MM-dd"),
            endDate = start.AddDays(i * 7 + 5).ToString("yyyy-MM-dd"),
            notifyAudience = "Tất cả",
            allowLate = key is "outline" or "midterm" or "final" ? true : null
        }).ToList();
        tweak?.Invoke(list);
        // PDR-041: mốc bật nộp trễ phải có hạn trễ sau hạn thường; mặc định một ngày sau ngày kết thúc.
        foreach (var m in list.Where(m => m.allowLate == true && m.lateEndDate is null))
            if (DateOnly.TryParseExact(m.endDate, "yyyy-MM-dd", out var end)) m.lateEndDate = end.AddDays(1).ToString("yyyy-MM-dd");
        return list;
    }

    private sealed class MilestoneBody
    {
        public string key { get; set; } = "";
        public string startDate { get; set; } = "";
        public string endDate { get; set; } = "";
        public string notifyAudience { get; set; } = "";
        public bool? allowLate { get; set; }
        public string? lateEndDate { get; set; }
    }

    private async Task<string> LoginAs(UserRole role)
    {
        var email = _factory.Users.Add(role, "matkhau123", mustChange: false, code: null);
        var response = await Client().PostAsJsonAsync("/api/auth/login", new { email, password = "matkhau123" });
        response.EnsureSuccessStatusCode();
        var header = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith($"{CookieName}="));
        return header[(CookieName.Length + 1)..header.IndexOf(';')];
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string url, string? cookie, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (cookie is not null) request.Headers.Add("Cookie", $"{CookieName}={cookie}");
        if (body is not null) request.Content = JsonContent.Create(body);
        return await Client().SendAsync(request);
    }

    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    public sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly DbContextOptions<ApplicationDbContext> _options;
        public AuthApiTests.TestUserStore Users { get; } = new();

        public Factory()
        {
            _connection.Open();
            _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
            using var db = new ApplicationDbContext(_options);
            db.Database.EnsureCreated();
        }

        // Người tham gia đợt phải có trong bảng Users của SQLite (tài khoản đăng nhập nằm ở kho trong bộ nhớ).
        public async Task<Guid> SeedUser(UserRole role, string code, string name, string unit)
        {
            using var db = new ApplicationDbContext(_options);
            return await RoundWorkflowTests.SeedUser(db, role, code, name, unit);
        }

        // Một đề tài Chưa đăng ký của một GV mới trong đợt (GV không cần là người tham gia để công bố).
        public async Task SeedTopic(Guid roundId)
        {
            using var db = new ApplicationDbContext(_options);
            var lecturer = await RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, $"GV{Guid.NewGuid().ToString("N")[..8]}", "Giảng viên", "CNPM");
            db.ThesisTopics.Add(new ThesisTopic
            {
                RoundId = roundId, Number = 1, Title = "Đề tài mẫu", Field = "CNPM", Description = "Mô tả", SupervisorId = lecturer
            });
            await db.SaveChangesAsync();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(TestConfiguration.Values));
            builder.ConfigureServices(services =>
            {
                services.RemoveBackgroundJobs();
                services.RemoveAll<IUserRepository>();
                services.AddSingleton<IUserRepository>(Users.Repository);
                services.RemoveAll<IRoundRepository>();
                services.AddScoped<IRoundRepository>(_ => new RoundRepository(new ApplicationDbContext(_options)));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _connection.Dispose();
        }
    }
}
