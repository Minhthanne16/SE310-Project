using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Application.Common.Storage;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Topics;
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

// Hợp đồng HTTP của /api/topics (PDR-053) và luồng kiểm chứng của P03-S01:
// GV gửi → Giáo vụ công bố → SV xem.
public sealed class TopicApiTests : IClassFixture<TopicApiTests.Factory>
{
    private const string CookieName = "qlkltn_access";
    private readonly Factory _factory;

    public TopicApiTests(Factory factory) => _factory = factory;

    private sealed record Account(string Cookie, Guid Id, string Code, string Email);

    // PDR-068 (P9b): lời mời giữ chỗ chỉ sinh viên được mời xử lý.
    [Fact]
    public async Task ReservationsOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [student.Code]);
        var missing = Guid.NewGuid();
        foreach (var (method, url) in new[]
                 {
                     (HttpMethod.Get, $"/api/topics/reservations/mine?roundId={roundId}"),
                     (HttpMethod.Post, $"/api/topics/reservations/{missing}/confirm"),
                     (HttpMethod.Post, $"/api/topics/reservations/{missing}/decline")
                 })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(method, url, null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(method, url, staff)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(method, url, lecturer)).StatusCode);
        }
        var mine = await Send(HttpMethod.Get, $"/api/topics/reservations/mine?roundId={roundId}", student);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Empty((await ReadJson(mine)).GetProperty("data").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/topics/reservations/{missing}/confirm", student)).StatusCode);
    }

    // B04 (PDR-084 mục 3): chặn nhóm 3 ở API trên ghi danh, đề xuất và xác nhận giữ chỗ, kể cả đợt cũ cấu hình 3.
    [Fact]
    public async Task GroupOfThreeIsBlockedAcrossRegisterProposalAndReservationOverHttpEvenOnLegacyRound()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var s1 = await Login(UserRole.Student);
        var s2 = await Login(UserRole.Student);
        var s3 = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [s1.Code, s2.Code, s3.Code]);

        // Đặt đợt cũ MaxGroupSize = 3 trực tiếp trong DB.
        await _factory.Db(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == roundId)).MaxGroupSize = 3;
            await db.SaveChangesAsync();
        });

        // Tạo đề tài với 2 lời mời giữ chỗ hợp lệ + 1 đề tài trống để ghi danh.
        var topicForReserveRes = await Send(HttpMethod.Post, "/api/topics", lecturer, new
        {
            roundId, title = "Đề tài giữ chỗ API", field = "CNPM", description = "Mô tả",
            reservedStudentIds = new[] { s1.Id, s2.Id }
        });
        Assert.Equal(HttpStatusCode.Created, topicForReserveRes.StatusCode);
        var topicForReserveId = (await ReadJson(topicForReserveRes)).GetProperty("data").GetProperty("id").GetGuid();

        var topicForRegisterRes = await Send(HttpMethod.Post, "/api/topics", lecturer, new
        {
            roundId, title = "Đề tài ghi danh API", field = "CNPM", description = "Mô tả"
        });
        Assert.Equal(HttpStatusCode.Created, topicForRegisterRes.StatusCode);
        var topicForRegisterId = (await ReadJson(topicForRegisterRes)).GetProperty("data").GetProperty("id").GetGuid();

        // Thêm lời mời thứ 3 kiểu dữ liệu cũ.
        var thirdReservationId = Guid.NewGuid();
        await _factory.Db(async db =>
        {
            db.TopicReservations.Add(new TopicReservation
            {
                Id = thirdReservationId,
                TopicId = topicForReserveId,
                RoundId = roundId,
                StudentId = s3.Id,
                CreatedById = lecturer.Id,
                Status = ReservationStatus.Pending,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        await _factory.EndSubmission(roundId);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff)).StatusCode);

        // 1. Ghi danh 3 SV -> 400 BadRequest.
        var regThree = await Send(HttpMethod.Post, $"/api/topics/{topicForRegisterId}/registration", s1,
            new { memberCodes = new[] { s2.Code, s3.Code } });
        Assert.Equal(HttpStatusCode.BadRequest, regThree.StatusCode);
        Assert.Contains("tối đa 2 sinh viên", (await ReadJson(regThree)).GetProperty("message").GetString());

        // 2. Đề xuất 3 SV -> 400 BadRequest.
        var propThree = await Send(HttpMethod.Post, "/api/topics/proposals", s1, new
        {
            roundId, supervisorId = lecturer.Id, title = "Đề xuất 3 SV API", field = "CNPM", description = "Mô tả",
            memberCodes = new[] { s2.Code, s3.Code }
        });
        Assert.Equal(HttpStatusCode.BadRequest, propThree.StatusCode);
        Assert.Contains("tối đa 2 sinh viên", (await ReadJson(propThree)).GetProperty("message").GetString());

        // 3. Xác nhận giữ chỗ: s1 và s2 thành công, s3 bị chặn 409.
        var r1 = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/reservations/mine?roundId={roundId}", s1)))
            .GetProperty("data")[0].GetProperty("id").GetGuid();
        var r2 = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/reservations/mine?roundId={roundId}", s2)))
            .GetProperty("data")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/topics/reservations/{r1}/confirm", s1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/topics/reservations/{r2}/confirm", s2)).StatusCode);
        var confirmThird = await Send(HttpMethod.Post, $"/api/topics/reservations/{thirdReservationId}/confirm", s3);
        Assert.Equal(HttpStatusCode.Conflict, confirmThird.StatusCode);
    }

    // PDR-079 (P8): Đề tài đang hướng dẫn và đánh dấu đã xem chỉ dành cho Giảng viên.
    [Fact]
    public async Task SupervisedTopicsOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        await RunningRound(staff, [lecturer.Code], [student.Code]);
        var missing = Guid.NewGuid();
        foreach (var (method, url) in new[] { (HttpMethod.Get, "/api/topics/supervised"), (HttpMethod.Get, $"/api/topics/{missing}/supervision"), (HttpMethod.Post, $"/api/topics/{missing}/seen") })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(method, url, null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(method, url, staff)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(method, url, student)).StatusCode);
        }
        var list = await Send(HttpMethod.Get, "/api/topics/supervised", lecturer);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Empty((await ReadJson(list)).GetProperty("data").GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/topics/{missing}/seen", lecturer)).StatusCode);
    }

    // PDR-079 (P7): tab Sinh viên trang đợt Giảng viên; chỉ Giảng viên hướng dẫn của đợt (G2: tạm).
    [Fact]
    public async Task LecturerRoundStudentsOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var outsider = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [student.Code]);
        var url = $"/api/rounds/{roundId}/students/status";

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, url, outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/rounds/{Guid.NewGuid()}/students/status", lecturer)).StatusCode);
        var ok = await Send(HttpMethod.Get, $"{url}?search={Uri.EscapeDataString(student.Code)}", lecturer);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var data = (await ReadJson(ok)).GetProperty("data");
        Assert.Equal(1, data.GetProperty("total").GetInt32());
        var row = data.GetProperty("items")[0];
        Assert.Equal(student.Code, row.GetProperty("code").GetString());
        Assert.Equal("NoGroup", row.GetProperty("state").GetString());

        foreach (var (reviewer, committee) in new[] { (true, false), (false, true) })
        {
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put,
                $"/api/rounds/{roundId}/lecturers/{lecturer.Id}/roles", staff,
                new { isSupervisor = false, isReviewer = reviewer, isCommittee = committee })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, url, lecturer)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete,
            $"/api/rounds/{roundId}/lecturers/{lecturer.Id}", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, url, lecturer)).StatusCode);
    }

    // PDR-089: tab Thành viên của trang đợt Sinh viên; chỉ Sinh viên của đợt, không lộ email.
    [Fact]
    public async Task StudentRoundMembersOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var outsider = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [student.Code]);
        var url = $"/api/rounds/{roundId}/members";

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, staff)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, url, outsider)).StatusCode);
        var ok = await Send(HttpMethod.Get, url, student);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var data = (await ReadJson(ok)).GetProperty("data");
        Assert.Equal(student.Code, data.GetProperty("students")[0].GetProperty("code").GetString());
        Assert.Equal(lecturer.Code, data.GetProperty("lecturers")[0].GetProperty("code").GetString());
        Assert.DoesNotContain("email", data.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    // PDR-079 (P6a): Xuất hồ sơ đợt chỉ Giáo vụ; điểm/PDF bị chặn 409 kèm dữ liệu khi chưa xác nhận hết.
    [Fact]
    public async Task RoundDossierExportOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [student.Code]);
        var url = $"/api/rounds/{roundId}/export?sections=councils,lecturers";

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, lecturer)).StatusCode);
        var missing = await Send(HttpMethod.Get, $"/api/rounds/{Guid.NewGuid()}/export?sections=topics", staff);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.False((await ReadJson(missing)).GetProperty("success").GetBoolean());
        foreach (var bad in new[] { "", "topics,topics", "topics,x" })
        {
            var invalid = await Send(HttpMethod.Get, $"/api/rounds/{roundId}/export?sections={bad}", staff);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.False((await ReadJson(invalid)).GetProperty("success").GetBoolean());
        }

        // Đợt chưa có đề tài nào xác nhận: đòi điểm hoặc PDF trả 409, unconfirmedCount = 0 (OQ-042(c)).
        foreach (var blocked in new[] { "scores", "topics,files" })
        {
            var conflict = await Send(HttpMethod.Get, $"/api/rounds/{roundId}/export?sections={blocked}", staff);
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            var body = await ReadJson(conflict);
            Assert.False(body.GetProperty("success").GetBoolean());
            Assert.Equal(0, body.GetProperty("data").GetProperty("unconfirmedCount").GetInt32());
            Assert.Equal(0, body.GetProperty("data").GetProperty("topics").GetArrayLength());
        }

        // Mục không điểm vẫn xuất được: tệp .xlsx.
        var ok = await Send(HttpMethod.Get, url, staff);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ok.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("ho-so-dot-", ok.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.EndsWith(".xlsx", ok.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        var bytes = await ok.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
    }

    [Fact]
    public async Task StatisticsAndAllExportsRequireAcademicAffairsOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [student.Code]);

        // CSV lẻ (topics/registrations/grades.csv) đã bỏ ở P6b, thay bằng Xuất hồ sơ đợt (RoundDossierExportOverHttp).
        {
            var url = $"/api/statistics/{roundId}";
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, url, null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, student)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, url, lecturer)).StatusCode);
        }

        // Trang chủ Giáo vụ (PDR-079 P3): chỉ Giáo vụ; thẻ đợt có số thật, dòng có trường action.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/statistics/overview", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/statistics/overview", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/statistics/overview", lecturer)).StatusCode);
        var overview = (await ReadJson(await Send(HttpMethod.Get, "/api/statistics/overview", staff))).GetProperty("data");
        var card = overview.GetProperty("rounds").EnumerateArray().Single(r => r.GetProperty("roundId").GetGuid() == roundId);
        Assert.Equal(0, card.GetProperty("topicsScored").GetInt32());
        Assert.Equal(0, card.GetProperty("topicsWithDeviation").GetInt32());
        Assert.All(overview.GetProperty("alerts").EnumerateArray(), a => Assert.True(a.TryGetProperty("action", out _)));
        // Khối "Mới cập nhật" (P4) nằm trong cùng response.
        Assert.Equal(System.Text.Json.JsonValueKind.Array, overview.GetProperty("feed").ValueKind);

        var snapshot = (await ReadJson(await Send(HttpMethod.Get, $"/api/statistics/{roundId}", staff)))
            .GetProperty("data");
        Assert.Empty(snapshot.GetProperty("items").EnumerateArray());
        Assert.Equal(1, snapshot.GetProperty("students").GetArrayLength());
        Assert.Equal(1, snapshot.GetProperty("loads").GetArrayLength());
        Assert.Empty(snapshot.GetProperty("grades").EnumerateArray());
        Assert.Equal(0, snapshot.GetProperty("gradeDistribution").GetProperty("students").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/statistics/{roundId}/grades.csv", staff)).StatusCode);
    }

    [Fact]
    public async Task StatisticsTotalsMatchPersistedGroups()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var rep = await Login(UserRole.Student);
        var partner = await Login(UserRole.Student);
        var unassigned = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [rep.Code, partner.Code, unassigned.Code]);
        var first = (await ReadJson(await Send(HttpMethod.Post, "/api/topics", lecturer,
            NewTopic(roundId, title: "Đề tài nhóm hai SV")))).GetProperty("data").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await Send(HttpMethod.Post, "/api/topics", lecturer,
            NewTopic(roundId, title: "Đề tài chưa đăng ký"))).StatusCode);
        await _factory.EndSubmission(roundId);
        Assert.Equal(HttpStatusCode.OK,
            (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await Send(HttpMethod.Post, $"/api/topics/{first}/registration", rep,
                new { memberCodes = new[] { partner.Code } })).StatusCode);

        var payload = (await ReadJson(await Send(HttpMethod.Get, $"/api/statistics/{roundId}", staff)))
            .GetProperty("data");
        var items = payload.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(3, payload.GetProperty("students").GetArrayLength());
        Assert.Equal(2, payload.GetProperty("loads")[0].GetProperty("count").GetInt32());
        var grouped = Assert.Single(items, item => item.GetProperty("topic").GetProperty("id").GetGuid() == first);
        Assert.Equal(2, grouped.GetProperty("topic").GetProperty("group").GetArrayLength());
        Assert.True(grouped.GetProperty("stages")[0].GetBoolean());
        Assert.Equal(1, items.Count(item => item.GetProperty("stages")[0].GetBoolean()));
    }

    [Fact]
    public async Task ThesisDecisionsRequireTheCorrectRoleOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Post, $"/api/topics/{id}/thesis/extension", null,
            new { endDate = "2026-12-01", reason = "Ngoại lệ" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/topics/{id}/thesis/extension", student,
            new { endDate = "2026-12-01", reason = "Ngoại lệ" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/topics/{id}/thesis/ineligible", lecturer,
            new { reason = "Không nộp" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/topics/{id}/thesis/lock", staff,
            new { submissionId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/topics/{id}/thesis/extension", staff,
            new { endDate = "2026-12-01", reason = "Ngoại lệ" })).StatusCode);
    }

    [Fact]
    public async Task LecturerSubmitsStaffPublishesStudentSees()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var otherLecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code, otherLecturer.Code], [student.Code]);

        var mine = await ReadJson(await Send(HttpMethod.Get, $"/api/topics/mine?roundId={roundId}", lecturer));
        Assert.True(mine.GetProperty("data").GetProperty("round").GetProperty("canSubmit").GetBoolean());

        var created = await Send(HttpMethod.Post, "/api/topics", lecturer, NewTopic(roundId));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var topic = (await ReadJson(created)).GetProperty("data");
        var id = topic.GetProperty("id").GetGuid();
        Assert.Equal("DT-001", topic.GetProperty("code").GetString());
        Assert.Equal("Chưa đăng ký", topic.GetProperty("status").GetString());
        Assert.Equal("all", topic.GetProperty("canEdit").GetString());

        var hidden = await Send(HttpMethod.Get, $"/api/topics/published?roundId={roundId}", student);
        Assert.Equal(HttpStatusCode.Conflict, hidden.StatusCode);
        Assert.Equal("Giáo vụ chưa công bố danh sách đề tài của đợt.", (await ReadJson(hidden)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/topics/{id}", student)).StatusCode);

        var staffList = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics?roundId={roundId}", staff))).GetProperty("data");
        Assert.Equal(1, staffList.GetProperty("items").GetArrayLength());
        Assert.Equal(2, staffList.GetProperty("loads").GetArrayLength());

        // Không công bố sớm: còn trong hạn GV gửi đề tài thì bị chặn (PDR-048).
        var early = await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("Chỉ công bố danh sách đề tài sau khi hết hạn giảng viên gửi đề tài.", (await ReadJson(early)).GetProperty("message").GetString());
        await _factory.EndSubmission(roundId);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff)).StatusCode);

        var published = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/published?roundId={roundId}", student))).GetProperty("data");
        Assert.Equal("Hệ thống gợi ý khóa học", published.GetProperty("items")[0].GetProperty("title").GetString());
        var studentDetail = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{id}", student))).GetProperty("data");
        Assert.Equal(0, studentDetail.GetProperty("history").GetArrayLength());

        var retitle = await Send(HttpMethod.Put, $"/api/topics/{id}", lecturer, NewTopic(roundId, title: "Tên khác"));
        Assert.Equal(HttpStatusCode.Conflict, retitle.StatusCode);
        // Sau công bố GV chỉ xem: không sửa nội dung, tài khoản khác cũng không sửa hộ.
        var content = await Send(HttpMethod.Put, $"/api/topics/{id}", lecturer, NewTopic(roundId, description: "Mô tả mới"));
        Assert.Equal(HttpStatusCode.Conflict, content.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/api/topics/{id}", otherLecturer, NewTopic(roundId, description: "Sửa hộ"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/api/topics/{id}", lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/api/topics", lecturer, NewTopic(roundId))).StatusCode);

        var staffDetail = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{id}", staff))).GetProperty("data");
        Assert.Equal(
            ["Công bố danh sách đề tài", "Gửi đề tài"],
            staffDetail.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("action").GetString()));
        // Lịch sử công bố ghi đúng Giáo vụ đã công bố, không phải "Hệ thống".
        var publishEntry = staffDetail.GetProperty("history").EnumerateArray()
            .Single(h => h.GetProperty("action").GetString() == "Công bố danh sách đề tài");
        Assert.Equal(_factory.Users.Find(staff.Email).FullName, publishEntry.GetProperty("actor").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/topics/{id}", otherLecturer)).StatusCode);
    }

    [Fact]
    public async Task EachEndpointIsLimitedToItsRole()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [student.Code]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, $"/api/topics?roundId={roundId}", null)).StatusCode);
        foreach (var (who, method, url) in new (Account, HttpMethod, string)[]
        {
            (lecturer, HttpMethod.Get, $"/api/topics?roundId={roundId}"),
            (student, HttpMethod.Get, $"/api/topics?roundId={roundId}"),
            (staff, HttpMethod.Get, $"/api/topics/mine?roundId={roundId}"),
            (lecturer, HttpMethod.Get, $"/api/topics/published?roundId={roundId}"),
            (staff, HttpMethod.Post, "/api/topics"),
            (student, HttpMethod.Post, "/api/topics")
        })
        {
            var response = await Send(method, url, who, method == HttpMethod.Post ? NewTopic(roundId) : null);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.False((await ReadJson(response)).GetProperty("success").GetBoolean());
        }

        // GV/SV không thuộc đợt bị chặn dù đúng vai trò.
        var outsider = await Login(UserRole.Lecturer);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/api/topics", outsider, NewTopic(roundId))).StatusCode);
        var otherStudent = await Login(UserRole.Student);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/topics/published?roundId={roundId}", otherStudent)).StatusCode);
    }

    [Fact]
    public async Task StudentsRegisterAsAGroupAndOnlyTheRepresentativeCancels()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var rep = await Login(UserRole.Student);
        var partner = await Login(UserRole.Student);
        var other = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code], [rep.Code, partner.Code, other.Code]);
        var topicId = (await ReadJson(await Send(HttpMethod.Post, "/api/topics", lecturer, NewTopic(roundId))))
            .GetProperty("data").GetProperty("id").GetGuid();
        await _factory.EndSubmission(roundId);
        await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff);

        var badMember = await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", rep, new { memberCodes = new[] { "khong-co" } });
        Assert.Equal(HttpStatusCode.BadRequest, badMember.StatusCode);
        Assert.Equal("Mã sinh viên khong-co không tồn tại hoặc không thuộc đợt.", (await ReadJson(badMember)).GetProperty("message").GetString());

        var registered = await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", rep, new { memberCodes = new[] { partner.Code } });
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        var data = (await ReadJson(registered)).GetProperty("data");
        Assert.Equal(rep.Id, data.GetProperty("group").GetProperty("representativeId").GetGuid());
        Assert.Equal(2, data.GetProperty("group").GetProperty("members").GetArrayLength());
        Assert.Equal("Đã đăng ký", data.GetProperty("topic").GetProperty("status").GetString());
        Assert.True(data.GetProperty("canCancel").GetBoolean());

        // PDR-061: Kiểm tra round và email trong TopicDetailDto cho các vai trò
        var repTopic = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{topicId}", rep))).GetProperty("data");
        Assert.Equal(roundId, repTopic.GetProperty("round").GetProperty("id").GetGuid());
        Assert.StartsWith("Đợt đề tài ", repTopic.GetProperty("round").GetProperty("name").GetString());
        Assert.Equal("Đang diễn ra", repTopic.GetProperty("round").GetProperty("status").GetString());
        Assert.Equal(lecturer.Email, repTopic.GetProperty("supervisor").GetProperty("email").GetString());
        var repMembers = repTopic.GetProperty("group").EnumerateArray().ToList();
        var repInRepView = repMembers.Single(m => m.GetProperty("id").GetGuid() == rep.Id);
        var partnerInRepView = repMembers.Single(m => m.GetProperty("id").GetGuid() == partner.Id);
        Assert.Equal(rep.Email, repInRepView.GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, partnerInRepView.GetProperty("email").ValueKind);

        var partnerTopic = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{topicId}", partner))).GetProperty("data");
        var partnerMembers = partnerTopic.GetProperty("group").EnumerateArray().ToList();
        var repInPartnerView = partnerMembers.Single(m => m.GetProperty("id").GetGuid() == rep.Id);
        var partnerInPartnerView = partnerMembers.Single(m => m.GetProperty("id").GetGuid() == partner.Id);
        Assert.Equal(JsonValueKind.Null, repInPartnerView.GetProperty("email").ValueKind);
        Assert.Equal(partner.Email, partnerInPartnerView.GetProperty("email").GetString());

        var supervisorTopic = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{topicId}", lecturer))).GetProperty("data");
        var supervisorMembers = supervisorTopic.GetProperty("group").EnumerateArray().ToList();
        Assert.Equal(rep.Email, supervisorMembers.Single(m => m.GetProperty("id").GetGuid() == rep.Id).GetProperty("email").GetString());
        Assert.Equal(partner.Email, supervisorMembers.Single(m => m.GetProperty("id").GetGuid() == partner.Id).GetProperty("email").GetString());

        var staffTopicDetail = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{topicId}", staff))).GetProperty("data");
        var staffMembers = staffTopicDetail.GetProperty("group").EnumerateArray().ToList();
        Assert.Equal(rep.Email, staffMembers.Single(m => m.GetProperty("id").GetGuid() == rep.Id).GetProperty("email").GetString());
        Assert.Equal(partner.Email, staffMembers.Single(m => m.GetProperty("id").GetGuid() == partner.Id).GetProperty("email").GetString());

        var taken = await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", other, new { memberCodes = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", lecturer, new { })).StatusCode);

        var partnerView = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/my-registration?roundId={roundId}", partner))).GetProperty("data");
        Assert.Equal(topicId, partnerView.GetProperty("topic").GetProperty("id").GetGuid());

        // Chỉ đại diện hủy được; thành viên còn lại không thấy quyền hủy.
        Assert.False(partnerView.GetProperty("canCancel").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"/api/topics/{topicId}/registration", partner)).StatusCode);
        var cancelled = await Send(HttpMethod.Delete, $"/api/topics/{topicId}/registration", rep);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var after = (await ReadJson(cancelled)).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, after.GetProperty("topic").ValueKind);
        Assert.Equal(2, after.GetProperty("group").GetProperty("members").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/api/topics/{topicId}/registration", rep)).StatusCode);

        var staffTopic = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{topicId}", staff))).GetProperty("data");
        Assert.Equal("Chưa đăng ký", staffTopic.GetProperty("status").GetString());
        Assert.Equal(0, staffTopic.GetProperty("group").GetArrayLength());
    }

    [Fact]
    public async Task MissingFieldsAre400WithMessagesPerField()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var roundId = await RunningRound(staff, [lecturer.Code], []);

        var response = await Send(HttpMethod.Post, "/api/topics", lecturer, new { roundId, title = "", field = "", description = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ReadJson(response)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("Nhập tên đề tài.", errors);
        Assert.Contains("Chọn lĩnh vực.", errors);
        Assert.Contains("Nhập mô tả đề tài.", errors);
    }

    // P04-S01 qua HTTP: multipart, tải PDF, phân quyền theo vai trò và mã lỗi (PDR-013, PDR-057).
    [Fact]
    public async Task OutlineEndpointsOverHttp()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var otherLecturer = await Login(UserRole.Lecturer);
        var rep = await Login(UserRole.Student);
        var outsider = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code, otherLecturer.Code], [rep.Code, outsider.Code]);
        var topicId = (await ReadJson(await Send(HttpMethod.Post, "/api/topics", lecturer, NewTopic(roundId))))
            .GetProperty("data").GetProperty("id").GetGuid();
        await _factory.EndSubmission(roundId);
        await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff);
        await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", rep, new { memberCodes = Array.Empty<string>() });
        var url = $"/api/topics/{topicId}/outline";
        var pdf = System.Text.Encoding.UTF8.GetBytes("%PDF-1.7\nđề cương\nstartxref\n0\n%%EOF");

        var empty = await ReadJson(await Send(HttpMethod.Get, url, rep));
        Assert.Equal("member", empty.GetProperty("data").GetProperty("viewerRole").GetString());
        Assert.True(empty.GetProperty("data").GetProperty("canSubmit").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, url, outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, url, otherLecturer)).StatusCode);
        Assert.Equal("staff", (await ReadJson(await Send(HttpMethod.Get, url, staff))).GetProperty("data").GetProperty("viewerRole").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(url, rep, null, "a.pdf")).StatusCode);
        var notPdf = await Upload(url, rep, System.Text.Encoding.UTF8.GetBytes("hello"), "a.pdf");
        Assert.Equal(HttpStatusCode.BadRequest, notPdf.StatusCode);
        Assert.Equal("Tệp không phải PDF.", (await ReadJson(notPdf)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Upload(url, lecturer, pdf, "a.pdf")).StatusCode);

        var submitted = await Upload(url, rep, pdf, "De cuong nhom.pdf", "Bản đầu");
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var v1 = (await ReadJson(submitted)).GetProperty("data").GetProperty("submissions")[0];
        Assert.Equal(1, v1.GetProperty("versionNo").GetInt32());
        Assert.Equal("Bản đầu", v1.GetProperty("note").GetString());
        var v1Id = v1.GetProperty("id").GetGuid();

        var file = await Send(HttpMethod.Get, $"{url}/submissions/{v1Id}/file", lecturer);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("application/pdf", file.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", file.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("attachment", file.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(pdf, await file.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"{url}/submissions/{v1Id}/file", outsider)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"{url}/requests", rep, new { content = "x" })).StatusCode);
        var blank = await Send(HttpMethod.Post, $"{url}/requests", lecturer, new { content = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        var created = await Send(HttpMethod.Post, $"{url}/requests", lecturer, new { content = "Bổ sung phạm vi" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var requestId = (await ReadJson(created)).GetProperty("data").GetProperty("requests")[0].GetProperty("id").GetGuid();

        var studentView = (await ReadJson(await Send(HttpMethod.Get, url, rep))).GetProperty("data");
        Assert.Equal("open", studentView.GetProperty("requests")[0].GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"{url}/requests/{requestId}/resolve", rep)).StatusCode);

        var blocked = await Send(HttpMethod.Post, $"{url}/approve", lecturer, new { submissionId = v1Id });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("Còn 1 yêu cầu chỉnh sửa chưa hoàn tất.", (await ReadJson(blocked)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"{url}/requests/{requestId}/resolve", lecturer)).StatusCode);

        var v2Id = (await ReadJson(await Upload(url, rep, pdf, "v2.pdf", "Đã bổ sung phạm vi")))
            .GetProperty("data").GetProperty("submissions")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"{url}/submissions/{v2Id}/comment", lecturer, new { comment = "Ổn" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"{url}/requests/{requestId}/resolve", lecturer)).StatusCode);
        var approved = await Send(HttpMethod.Post, $"{url}/approve", lecturer, new { submissionId = v2Id });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal(2, (await ReadJson(approved)).GetProperty("data").GetProperty("approvedVersionNo").GetInt32());

        var detail = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{topicId}", rep))).GetProperty("data");
        Assert.Equal(JsonValueKind.String, detail.GetProperty("outlineApprovedAt").ValueKind);
        Assert.Equal(2, detail.GetProperty("submissions").GetArrayLength());
        var mine = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/mine?roundId={roundId}", lecturer))).GetProperty("data");
        Assert.Equal(2, mine.GetProperty("items")[0].GetProperty("outline").GetProperty("versions").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Upload(url, rep, pdf, "v3.pdf")).StatusCode);
    }

    private async Task<HttpResponseMessage> Upload(string url, Account who, byte[]? content, string fileName, string? note = null)
    {
        var form = new MultipartFormDataContent();
        if (content is not null)
        {
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
            form.Add(part, "file", fileName);
        }
        if (note is not null) form.Add(new StringContent(note), "note");
        var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/submissions") { Content = form };
        request.Headers.Add("Cookie", $"{CookieName}={who.Cookie}");
        return await Client().SendAsync(request);
    }

    // P04-S02, PDR-056: hợp đồng HTTP của nộp/đọc báo cáo.
    [Fact]
    public async Task GroupSubmitsReportsAndOnlyRelatedPeopleDownload()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var lecturer = await Login(UserRole.Lecturer);
        var otherLecturer = await Login(UserRole.Lecturer);
        var student = await Login(UserRole.Student);
        var outsider = await Login(UserRole.Student);
        var roundId = await RunningRound(staff, [lecturer.Code, otherLecturer.Code], [student.Code, outsider.Code]);
        var topicId = (await ReadJson(await Send(HttpMethod.Post, "/api/topics", lecturer, NewTopic(roundId)))).GetProperty("data").GetProperty("id").GetGuid();
        await _factory.EndSubmission(roundId);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", student, new { memberCodes = Array.Empty<string>() })).StatusCode);
        var url = $"/api/topics/{topicId}/submissions";

        static MultipartFormDataContent Form(string kind, byte[]? content, string fileName = "bao-cao.pdf", string? note = null)
        {
            var form = new MultipartFormDataContent { { new StringContent(kind), "kind" } };
            if (note is not null) form.Add(new StringContent(note), "note");
            if (content is not null) form.Add(new ByteArrayContent(content), "file", fileName);
            return form;
        }

        // Còn trong thời gian đăng ký thì chưa nộp được.
        var early = await Send(HttpMethod.Post, url, student, Form("midterm", SubmissionWorkflowTests.Pdf()));
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        // Hết hạn đăng ký: đề tài Đang thực hiện.
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        await _factory.Db(async db =>
        {
            var registration = await db.RoundMilestones.SingleAsync(m => m.RoundId == roundId && m.Key == MilestoneKey.TopicRegistration);
            registration.StartDate = today.AddDays(-2);
            registration.EndDate = today.AddDays(-1);
            await db.SaveChangesAsync();
        });
        // Chưa duyệt đề cương thì chưa nộp được báo cáo.
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, url, student, Form("midterm", SubmissionWorkflowTests.Pdf()))).StatusCode);
        await _factory.Db(db => db.ThesisTopics.Where(t => t.Id == topicId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.OutlineApprovedAt, DateTime.UtcNow)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, url, student, Form("midterm", null))).StatusCode);
        var fake = await Send(HttpMethod.Post, url, student, Form("midterm", "PK-0304 docx doi ten thanh pdf, khong co chu ky PDF"u8.ToArray(), "gia.pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        Assert.Equal("Tệp không phải PDF hợp lệ. Chỉ nhận tệp PDF.", (await ReadJson(fake)).GetProperty("message").GetString());
        var tooLarge = await Send(HttpMethod.Post, url, student, Form("midterm", SubmissionWorkflowTests.Pdf("to", 20 * 1024 * 1024 + 1)));
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Equal("Tệp vượt quá 20 MB. Giảm dung lượng tệp PDF rồi nộp lại.", (await ReadJson(tooLarge)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, url, student, Form("final", SubmissionWorkflowTests.Pdf()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, url, lecturer, Form("midterm", SubmissionWorkflowTests.Pdf()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, url, outsider, Form("midterm", SubmissionWorkflowTests.Pdf()))).StatusCode);

        var pdf = SubmissionWorkflowTests.Pdf("hop-dong");
        var created = await Send(HttpMethod.Post, url, student, Form("midterm", pdf, "Giữa kỳ.pdf", "Bản đầu"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadAsStringAsync();
        // Khóa object và thông tin storage không bao giờ ra frontend.
        Assert.DoesNotContain("objectKey", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("submissions/", body.Replace("/api/submissions/", string.Empty));
        var midterm = JsonDocument.Parse(body).RootElement.GetProperty("data").GetProperty("kinds")[0];
        Assert.Equal("midterm", midterm.GetProperty("kind").GetString());
        Assert.Equal("onTime", midterm.GetProperty("window").GetString());
        var version = midterm.GetProperty("versions")[0];
        Assert.Equal(1, version.GetProperty("version").GetInt32());
        Assert.Equal("Giữa kỳ.pdf", version.GetProperty("fileName").GetString());
        Assert.Equal(student.Code, version.GetProperty("submittedBy").GetProperty("code").GetString());
        var fileUrl = version.GetProperty("downloadUrl").GetString()!;

        foreach (var who in new[] { student, lecturer, staff })
        {
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, url, who)).StatusCode);
            var file = await Send(HttpMethod.Get, fileUrl, who);
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("application/pdf", file.Content.Headers.ContentType!.MediaType);
            Assert.Equal("attachment", file.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal("nosniff", file.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal(pdf, await file.Content.ReadAsByteArrayAsync());
        }
        foreach (var who in new[] { outsider, otherLecturer })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, url, who)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, fileUrl, who)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, fileUrl, null)).StatusCode);
    }

    private static object NewTopic(Guid roundId, string title = "Hệ thống gợi ý khóa học", string description = "Gợi ý theo lịch sử học tập.") => new
    {
        roundId, title, field = "Trí tuệ nhân tạo", description, requirements = "Biết Python"
    };

    // Đợt Đang diễn ra: đang trong mốc gửi đề tài, đăng ký còn hạn vài ngày (theo giờ thật vì API dùng đồng hồ hệ thống).
    private async Task<Guid> RunningRound(Account staff, string[] lecturers, string[] students)
    {
        var created = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", staff,
            new { name = $"Đợt đề tài {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "K1" }));
        var id = created.GetProperty("data").GetProperty("id").GetGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        string[] keys = ["topicSubmission", "topicRegistration", "outline", "midterm", "final", "reviewSchedule", "defenseSchedule", "grading", "finalize"];
        var milestones = keys.Select((key, i) => new
        {
            key,
            startDate = (i == 0 ? today.AddDays(-1) : today.AddDays(i * 3)).ToString("yyyy-MM-dd"),
            endDate = (i == 0 ? today.AddDays(1) : today.AddDays(i * 3 + 2)).ToString("yyyy-MM-dd"),
            notifyAudience = "Tất cả",
            allowLate = key is "outline" or "midterm" or "final" ? (bool?)true : null,
            // PDR-041: mốc bật nộp trễ phải có hạn trễ sau hạn thường.
            lateEndDate = key is "outline" or "midterm" or "final" ? today.AddDays(i * 3 + 3).ToString("yyyy-MM-dd") : null
        }).ToList();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/rounds/{id}/milestones", staff, new { milestones })).StatusCode);
        if (lecturers.Length > 0)
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{id}/lecturers", staff, new { codes = lecturers })).StatusCode);
        if (students.Length > 0)
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{id}/students", staff, new { codes = students })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{id}/open", staff)).StatusCode);
        return id;
    }

    // Đăng nhập qua kho người dùng trong bộ nhớ; cùng tài khoản (cùng Id, mã) được chép vào SQLite để làm người tham gia đợt.
    private async Task<Account> Login(UserRole role)
    {
        var code = $"{role.ToString()[..2].ToUpperInvariant()}{Guid.NewGuid().ToString("N")[..8]}";
        var email = _factory.Users.Add(role, "matkhau123", mustChange: false, code: code);
        var user = _factory.Users.Find(email);
        await _factory.CopyUser(user);
        var response = await Client().PostAsJsonAsync("/api/auth/login", new { email, password = "matkhau123" });
        response.EnsureSuccessStatusCode();
        var header = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith($"{CookieName}="));
        return new Account(header[(CookieName.Length + 1)..header.IndexOf(';')], user.Id, code, email);
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string url, Account? who, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (who is not null) request.Headers.Add("Cookie", $"{CookieName}={who.Cookie}");
        if (body is not null) request.Content = body as HttpContent ?? JsonContent.Create(body);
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
        public InMemoryAvatarStorage Files { get; } = new();

        public Factory()
        {
            _connection.Open();
            _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
            using var db = new ApplicationDbContext(_options);
            db.Database.EnsureCreated();
        }

        // Công bố danh sách đề tài chỉ sau hết hạn "GV gửi đề tài" (PDR-048): đóng mốc này sau khi GV đã gửi xong.
        public Task EndSubmission(Guid roundId) => Db(async db =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var milestone = await db.RoundMilestones.SingleAsync(m => m.RoundId == roundId && m.Key == MilestoneKey.TopicSubmission);
            milestone.EndDate = today.AddDays(-1);
            await db.SaveChangesAsync();
        });

        public async Task Db(Func<ApplicationDbContext, Task> action)
        {
            using var db = new ApplicationDbContext(_options);
            await action(db);
        }

        public async Task CopyUser(User user)
        {
            using var db = new ApplicationDbContext(_options);
            db.Users.Add(new User
            {
                Id = user.Id, UserCode = user.UserCode, FullName = user.FullName, Email = user.Email, PasswordHash = "x",
                Role = user.Role, MustChangePassword = false,
                ClassName = user.Role == UserRole.Student ? "KTPM2023" : null,
                Department = user.Role == UserRole.Lecturer ? "CNPM" : null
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
                // Đợt và đề tài dùng chung một DbContext mỗi request, như khi chạy thật.
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<ApplicationDbContext>();
                services.AddScoped(_ => new ApplicationDbContext(_options));
                services.RemoveAll<IRoundRepository>();
                services.AddScoped<IRoundRepository, RoundRepository>();
                services.RemoveAll<ITopicRepository>();
                services.AddScoped<ITopicRepository, TopicRepository>();
                services.AddScoped<IScoreRepository, Backend.Infrastructure.Repositories.Evaluations.ScoreRepository>();
                services.RemoveAll<IGroupRepository>();
                services.AddScoped<IGroupRepository, GroupRepository>();
                services.RemoveAll<IDocumentStorage>();
                services.AddSingleton<IDocumentStorage>(Files);
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _connection.Dispose();
        }
    }
}
