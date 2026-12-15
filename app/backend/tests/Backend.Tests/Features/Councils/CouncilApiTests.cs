using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Backend.Tests;

// Hợp đồng HTTP của /api/councils (P06, PDR-063): vai trò, ApiResponse, mã lỗi, luồng Giáo vụ lập → công bố →
// Chủ tịch/Thư ký và nhóm xem lịch.
public sealed class CouncilApiTests : IClassFixture<TopicApiTests.Factory>
{
    private const string CookieName = "qlkltn_access";
    private readonly TopicApiTests.Factory _factory;

    public CouncilApiTests(TopicApiTests.Factory factory) => _factory = factory;

    private sealed record Account(string Cookie, Guid Id, string Code, string Email);

    private sealed record Setup(Account Staff, Account Supervisor, Account Chair, Account Secretary, Account Other, Account Rep,
        Guid RoundId, Guid TopicId, string Day);

    private static object Body(Setup s, string start = "07:30", string end = "08:15", Guid? chair = null, string room = "B4.12") => new
    {
        roundId = s.RoundId,
        name = $"Hội đồng {Guid.NewGuid():N}"[..20],
        chairId = chair ?? s.Chair.Id,
        secretaryId = s.Secretary.Id,
        date = s.Day,
        room,
        slots = new[] { new { topicId = s.TopicId, start, end } }
    };

    [Fact]
    public async Task EndpointsRequireLoginAndTheRightRole()
    {
        var s = await Prepare();
        var id = Guid.NewGuid();
        foreach (var (method, url, payload) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/councils?roundId={s.RoundId}", null),
            (HttpMethod.Post, "/api/councils/check", Body(s)),
            (HttpMethod.Post, "/api/councils", Body(s)),
            (HttpMethod.Put, $"/api/councils/{id}", Body(s)),
            (HttpMethod.Delete, $"/api/councils/{id}", null),
            (HttpMethod.Post, "/api/councils/publish", new { roundId = s.RoundId }),
            (HttpMethod.Post, $"/api/councils/{id}/cancel", new { reason = "x" }),
            (HttpMethod.Post, $"/api/councils/{id}/corrections", new { content = "x", reason = "y" }),
            (HttpMethod.Get, "/api/councils/mine", null)
        })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(method, url, null, payload)).StatusCode);
            var lecturerOnly = url.EndsWith("/mine", StringComparison.Ordinal);
            var wrong = lecturerOnly ? s.Staff : s.Chair;
            var response = await Send(method, url, wrong, payload);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.False((await ReadJson(response)).GetProperty("success").GetBoolean());
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(method, url, s.Rep, payload)).StatusCode);
        }
    }

    [Fact]
    public async Task StaffCreatesAndPublishesThenTheCouncilAndGroupSeeTheSchedule()
    {
        var s = await Prepare();

        var check = (await ReadJson(await Send(HttpMethod.Post, "/api/councils/check", s.Staff, Body(s)))).GetProperty("data");
        Assert.True(check.GetProperty("ok").GetBoolean());

        var created = await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var council = (await ReadJson(created)).GetProperty("data");
        Assert.Equal("Nháp", council.GetProperty("status").GetString());
        Assert.Equal(1, council.GetProperty("version").GetInt32());
        Assert.Equal("07:30", council.GetProperty("slots")[0].GetProperty("start").GetString());
        var councilId = council.GetProperty("id").GetGuid();

        // Nháp: nhóm vẫn chưa thấy lịch, nhưng Chủ tịch được gán xem được đề tài và hội đồng Nháp; GV khác vẫn 404.
        Assert.Equal(JsonValueKind.Null, (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Rep)))
            .GetProperty("data").GetProperty("defense").ValueKind);
        var draftChairTopic = await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Chair);
        Assert.Equal(HttpStatusCode.OK, draftChairTopic.StatusCode);
        Assert.False((await ReadJson(draftChairTopic)).GetProperty("data").GetProperty("defense").GetProperty("councilPublished").GetBoolean());
        Assert.Single((await ReadJson(await Send(HttpMethod.Get, "/api/councils/mine", s.Chair))).GetProperty("data").GetProperty("councils").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Other)).StatusCode);

        // Nháp không có ngày/phòng/giờ vẫn tạo được qua API.
        var emptyDraft = await Send(HttpMethod.Post, "/api/councils", s.Staff, new
        {
            roundId = s.RoundId,
            name = "Hội đồng Nháp trống lịch",
            chairId = s.Chair.Id,
            secretaryId = s.Secretary.Id,
            date = "",
            room = "",
            slots = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.Created, emptyDraft.StatusCode);
        var emptyDraftId = (await ReadJson(emptyDraft)).GetProperty("data").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, $"/api/councils/{emptyDraftId}", s.Staff)).StatusCode);

        var board = (await ReadJson(await Send(HttpMethod.Get, $"/api/councils?roundId={s.RoundId}", s.Staff))).GetProperty("data");
        Assert.Equal(1, board.GetProperty("stats").GetProperty("scheduled").GetInt32());
        Assert.Contains(board.GetProperty("lecturers").EnumerateArray(), l => l.GetProperty("code").GetString() == s.Chair.Code);

        var published = await Send(HttpMethod.Post, "/api/councils/publish", s.Staff, new { roundId = s.RoundId });
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.Equal(1, (await ReadJson(published)).GetProperty("data").GetProperty("published").GetInt32());

        var defense = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Rep))).GetProperty("data").GetProperty("defense");
        Assert.True(defense.GetProperty("councilPublished").GetBoolean());
        Assert.Equal($"{s.Day}T07:30:00", defense.GetProperty("start").GetString());
        Assert.Equal($"{s.Day}T08:15:00", defense.GetProperty("end").GetString());
        Assert.Equal("B4.12", defense.GetProperty("room").GetString());

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Chair)).StatusCode);
        Assert.Equal("council", (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}/outline", s.Secretary)))
            .GetProperty("data").GetProperty("viewerRole").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Other)).StatusCode);

        var mine = (await ReadJson(await Send(HttpMethod.Get, "/api/councils/mine", s.Chair))).GetProperty("data");
        var mineCouncil = mine.GetProperty("councils").EnumerateArray().Single();
        Assert.Equal(councilId, mineCouncil.GetProperty("id").GetGuid());
        Assert.Equal("chair", mineCouncil.GetProperty("myRole").GetString());
        Assert.Empty((await ReadJson(await Send(HttpMethod.Get, "/api/councils/mine", s.Other))).GetProperty("data").GetProperty("councils").EnumerateArray());
    }

    [Fact]
    public async Task ErrorsUseApiResponseWithTheRightStatus()
    {
        var s = await Prepare();

        var supervisor = await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s, chair: s.Supervisor.Id));
        Assert.Equal(HttpStatusCode.Conflict, supervisor.StatusCode);
        var json = await ReadJson(supervisor);
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Contains(json.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("là GVHD", StringComparison.Ordinal));

        var badTime = await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s, start: "7h30"));
        Assert.Equal(HttpStatusCode.BadRequest, badTime.StatusCode);
        Assert.Contains((await ReadJson(badTime)).GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("HH:MM", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/councils?roundId={Guid.NewGuid()}", s.Staff)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/councils/{Guid.NewGuid()}", s.Staff)).StatusCode);

        var created = (await ReadJson(await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s)))).GetProperty("data");
        var id = created.GetProperty("id").GetGuid();
        var update = new
        {
            name = created.GetProperty("name").GetString(), chairId = s.Chair.Id, secretaryId = s.Secretary.Id, date = s.Day, room = "B4.14",
            expectedVersion = 1, slots = new[] { new { topicId = s.TopicId, start = "08:00", end = "08:45" } }
        };
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/councils/{id}", s.Staff, update)).StatusCode);
        var stale = await Send(HttpMethod.Put, $"/api/councils/{id}", s.Staff, update);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("Hội đồng vừa được người khác sửa. Tải lại rồi thử lại.", (await ReadJson(stale)).GetProperty("message").GetString());

        await Send(HttpMethod.Post, "/api/councils/publish", s.Staff, new { roundId = s.RoundId, councilIds = new[] { id } });
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/api/councils/{id}", s.Staff)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/api/councils/{id}/cancel", s.Staff, new { reason = "" })).StatusCode);
        // Lịch đã công bố: sửa mà thiếu lý do là 400 (PDR-018).
        var noReason = await Send(HttpMethod.Put, $"/api/councils/{id}", s.Staff, update);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal("Nhập lý do sửa lịch đã công bố.", (await ReadJson(noReason)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/councils/{id}/cancel", s.Staff, new { reason = "Không đủ người" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/api/councils/{id}/cancel", s.Staff, new { reason = "Lặp" })).StatusCode);
    }

    // PDR-070 mục 3 qua HTTP: đổi vai trò bằng API của đợt rồi gọi hội đồng trực tiếp, không qua UI.
    [Fact]
    public async Task OnlyLecturersWithTheCommitteeRoleCanSitOnACouncil()
    {
        var s = await Prepare();
        Task<HttpResponseMessage> Roles(Account who, bool supervisor, bool reviewer, bool committee) =>
            Send(HttpMethod.Put, $"/api/rounds/{s.RoundId}/lecturers/{who.Id}/roles", s.Staff,
                new { isSupervisor = supervisor, isReviewer = reviewer, isCommittee = committee });

        Assert.Equal(HttpStatusCode.OK, (await Roles(s.Chair, true, true, false)).StatusCode);
        var rejected = await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s));
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Contains((await ReadJson(rejected)).GetProperty("errors").EnumerateArray(),
            e => e.GetString() == "Chủ tịch không có vai trò Hội đồng trong đợt.");

        Assert.Equal(HttpStatusCode.OK, (await Roles(s.Chair, false, false, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s))).StatusCode);
        // Đã ngồi hội đồng thì không bỏ được vai trò Hội đồng (PDR-070, PDR-030).
        Assert.Equal(HttpStatusCode.Conflict, (await Roles(s.Chair, true, false, false)).StatusCode);
    }

    // B01 qua HTTP API: đề tài chưa có SubmissionKind.Final bị chặn công bố, có Final mới công bố được.
    [Fact]
    public async Task PublishViaHttpRequiresFinalReportAndReturnsPerSlotResult()
    {
        var s = await Prepare(finalReport: false);
        var created = await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var blocked = await Send(HttpMethod.Post, "/api/councils/publish", s.Staff, new { roundId = s.RoundId });
        Assert.Equal(HttpStatusCode.OK, blocked.StatusCode);
        var blockedJson = (await ReadJson(blocked)).GetProperty("data");
        Assert.Equal(0, blockedJson.GetProperty("publishedSlots").GetInt32());
        Assert.Equal(1, blockedJson.GetProperty("skippedSlots").GetInt32());
        var slotResult = blockedJson.GetProperty("slotResults").EnumerateArray().Single();
        Assert.False(slotResult.GetProperty("ok").GetBoolean());
        Assert.True(slotResult.GetProperty("missingFinalReport").GetBoolean());
        Assert.Equal(JsonValueKind.Null, (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Rep)))
            .GetProperty("data").GetProperty("defense").ValueKind);

        // Nộp Final hợp lệ -> công bố lại thành công và sinh viên thấy lịch.
        await _factory.Db(async db =>
        {
            db.TopicSubmissions.Add(new Backend.Domain.Entities.TopicSubmission
            {
                TopicId = s.TopicId, Kind = Backend.Domain.Entities.SubmissionKind.Final, VersionNo = 1,
                ObjectKey = $"k/{s.TopicId}/final.pdf", FileName = "final.pdf", SizeBytes = 1024,
                SubmittedById = s.Rep.Id
            });
            await db.SaveChangesAsync();
        });
        var ok = await Send(HttpMethod.Post, "/api/councils/publish", s.Staff, new { roundId = s.RoundId });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var okJson = (await ReadJson(ok)).GetProperty("data");
        Assert.Equal(1, okJson.GetProperty("publishedSlots").GetInt32());
        Assert.True((await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", s.Rep)))
            .GetProperty("data").GetProperty("defense").GetProperty("councilPublished").GetBoolean());
    }

    // B03 (PDR-085): Giáo vụ và giảng viên thấy GVPB ngay; sinh viên (trong nhóm và SV khác) chỉ thấy sau khi lượt bảo vệ công bố.
    [Fact]
    public async Task ReviewerIdentityIsHiddenFromStudentsUntilDefenseSlotIsPublished()
    {
        var s = await Prepare();
        var bystander = await Login(UserRole.Student);
        var proposalStudent = await Login(UserRole.Student);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{s.RoundId}/students", s.Staff,
            new { codes = new[] { bystander.Code, proposalStudent.Code } })).StatusCode);

        // Tạo đề xuất sinh viên đã duyệt + lịch sử phân công phản biện cho cả đề tài chính và đề xuất.
        var proposalTopicId = Guid.NewGuid();
        var proposalGroupId = Guid.NewGuid();
        await _factory.Db(async db =>
        {
            var group = new ThesisGroup { Id = proposalGroupId, RoundId = s.RoundId, RepresentativeId = proposalStudent.Id };
            group.Members.Add(new GroupMember { RoundId = s.RoundId, StudentId = proposalStudent.Id });
            db.ThesisGroups.Add(group);
            var propTopic = new ThesisTopic
            {
                Id = proposalTopicId, RoundId = s.RoundId, Number = 99, Title = "Đề xuất SV B03", Field = "CNPM",
                Description = "Mô tả", Source = TopicSource.StudentProposal, Status = TopicStatus.InProgress,
                SupervisorId = s.Supervisor.Id, GroupId = proposalGroupId,
                OutlineApprovedAt = DateTime.UtcNow, OutlineApprovedById = s.Supervisor.Id
            };
            db.ThesisTopics.Add(propTopic);
            db.TopicSubmissions.Add(new TopicSubmission
            {
                TopicId = proposalTopicId, Kind = SubmissionKind.Final, VersionNo = 1,
                ObjectKey = $"k/{proposalTopicId}/final.pdf", FileName = "final-prop.pdf", SizeBytes = 1024,
                SubmittedById = proposalStudent.Id
            });
            await db.SaveChangesAsync();
        });

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/reviewer-assignments/{s.TopicId}", s.Staff,
            new { reviewerId = s.Other.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/reviewer-assignments/{proposalTopicId}", s.Staff,
            new { reviewerId = s.Other.Id })).StatusCode);

        // Xếp cả hai vào hội đồng Nháp (chưa công bố).
        var draft = await Send(HttpMethod.Post, "/api/councils", s.Staff, new
        {
            roundId = s.RoundId,
            name = "Hội đồng B03",
            chairId = s.Chair.Id,
            secretaryId = s.Secretary.Id,
            date = s.Day,
            room = "B4.12",
            slots = new[]
            {
                new { topicId = s.TopicId, start = "07:30", end = "08:15" },
                new { topicId = proposalTopicId, start = "08:15", end = "09:00" }
            }
        });
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);

        // Trước công bố: Giáo vụ, GVHD, GVPB, thành viên hội đồng đều thấy GVPB ngay.
        foreach (var viewer in new[] { s.Staff, s.Supervisor, s.Other, s.Chair })
        {
            var topicJson = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", viewer))).GetProperty("data");
            Assert.Equal(s.Other.Id, topicJson.GetProperty("reviewer").GetProperty("id").GetGuid());
        }

        // Trước công bố: sinh viên trong nhóm & sinh viên khác không thấy GVPB trên chi tiết, danh sách công bố, đăng ký và đề xuất.
        foreach (var studentViewer in new[] { s.Rep, bystander })
        {
            var detail = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", studentViewer))).GetProperty("data");
            Assert.Equal(JsonValueKind.Null, detail.GetProperty("reviewer").ValueKind);

            var pubList = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/published?roundId={s.RoundId}", studentViewer))).GetProperty("data").GetProperty("items");
            var pubItem = pubList.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == s.TopicId);
            Assert.Equal(JsonValueKind.Null, pubItem.GetProperty("reviewer").ValueKind);
        }

        var myRegBefore = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/my-registration?roundId={s.RoundId}", s.Rep))).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, myRegBefore.GetProperty("topic").GetProperty("reviewer").ValueKind);

        var myPropBefore = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/my-proposals?roundId={s.RoundId}", proposalStudent))).GetProperty("data")
            .GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == proposalTopicId);
        Assert.Equal(JsonValueKind.Null, myPropBefore.GetProperty("reviewer").ValueKind);
        Assert.DoesNotContain(myPropBefore.GetProperty("history").EnumerateArray(),
            h => h.GetProperty("category").GetString() == TopicHistoryCategories.Assignment);

        // Công bố CHỈ s.TopicId (gỡ Final của proposalTopicId để kiểm chứng công bố theo từng lượt).
        await _factory.Db(db => db.TopicSubmissions.Where(sub => sub.TopicId == proposalTopicId).ExecuteDeleteAsync());
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/councils/publish", s.Staff, new { roundId = s.RoundId })).StatusCode);

        // Sau công bố lượt s.TopicId: cả SV trong nhóm và SV khác đều thấy GVPB của s.TopicId; SV đề xuất chưa công bố vẫn không thấy.
        foreach (var studentViewer in new[] { s.Rep, bystander })
        {
            var detail = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}", studentViewer))).GetProperty("data");
            Assert.Equal(s.Other.Id, detail.GetProperty("reviewer").GetProperty("id").GetGuid());

            var pubList = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/published?roundId={s.RoundId}", studentViewer))).GetProperty("data").GetProperty("items");
            var pubItem = pubList.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == s.TopicId);
            Assert.Equal(s.Other.Id, pubItem.GetProperty("reviewer").GetProperty("id").GetGuid());
        }
        var myRegAfter = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/my-registration?roundId={s.RoundId}", s.Rep))).GetProperty("data");
        Assert.Equal(s.Other.Id, myRegAfter.GetProperty("topic").GetProperty("reviewer").GetProperty("id").GetGuid());

        var myPropStillDraft = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/my-proposals?roundId={s.RoundId}", proposalStudent))).GetProperty("data")
            .GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == proposalTopicId);
        Assert.Equal(JsonValueKind.Null, myPropStillDraft.GetProperty("reviewer").ValueKind);

        // Công bố lượt proposalTopicId -> sinh viên đề xuất cũng thấy GVPB.
        await _factory.Db(async db =>
        {
            db.TopicSubmissions.Add(new TopicSubmission
            {
                TopicId = proposalTopicId, Kind = SubmissionKind.Final, VersionNo = 1,
                ObjectKey = $"k/{proposalTopicId}/final.pdf", FileName = "final-prop.pdf", SizeBytes = 1024,
                SubmittedById = proposalStudent.Id
            });
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/councils/publish", s.Staff, new { roundId = s.RoundId })).StatusCode);

        var myPropAfter = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/my-proposals?roundId={s.RoundId}", proposalStudent))).GetProperty("data")
            .GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == proposalTopicId);
        Assert.Equal(s.Other.Id, myPropAfter.GetProperty("reviewer").GetProperty("id").GetGuid());
    }

    // B07 qua HTTP API: hội đồng Nháp có đủ thành viên + đề tài + lịch bắt buộc lý do; thông báo GV hội đồng, không báo SV; lưu RoundAuditEntries.
    [Fact]
    public async Task DeleteDraftViaHttpRequiresReasonWhenScheduledNotifiesLecturersAndAudits()
    {
        var s = await Prepare();
        var created = await Send(HttpMethod.Post, "/api/councils", s.Staff, Body(s));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var councilId = (await ReadJson(created)).GetProperty("data").GetProperty("id").GetGuid();

        // Thiếu lý do khi đã có thành viên + đề tài + lịch -> 400 BadRequest.
        var noReason = await Send(HttpMethod.Delete, $"/api/councils/{councilId}", s.Staff);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        // Có lý do -> 200 OK; thông báo cho Chair & Secretary, không thông báo Rep; RoundAuditEntries lưu lại sau xóa.
        var ok = await Send(HttpMethod.Delete, $"/api/councils/{councilId}", s.Staff, new { reason = "Sắp xếp lại phòng" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        await _factory.Db(async db =>
        {
            Assert.False(await db.DefenseCouncils.AnyAsync(c => c.Id == councilId));
            Assert.Equal(1, await db.Notifications.CountAsync(n => n.RecipientUserId == s.Chair.Id && n.Kind == NotificationKinds.Schedule && n.Text.Contains("Sắp xếp lại phòng")));
            Assert.Equal(1, await db.Notifications.CountAsync(n => n.RecipientUserId == s.Secretary.Id && n.Kind == NotificationKinds.Schedule && n.Text.Contains("Sắp xếp lại phòng")));
            Assert.Equal(0, await db.Notifications.CountAsync(n => n.RecipientUserId == s.Rep.Id && n.Kind == NotificationKinds.Schedule && n.Text.Contains("đã bị xóa")));
            var audit = await db.RoundAuditEntries.SingleOrDefaultAsync(a => a.RoundId == s.RoundId && a.Action == "DraftCouncilDeleted");
            Assert.NotNull(audit);
            Assert.Equal(s.Staff.Id, audit!.ActorUserId);
            Assert.Contains("Sắp xếp lại phòng", audit.Details);
        });
    }

    // Đợt đang diễn ra với một đề tài đã có nhóm và đề cương được duyệt (đặt trực tiếp trong database).
    private async Task<Setup> Prepare(bool finalReport = true)
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var supervisor = await Login(UserRole.Lecturer);
        var chair = await Login(UserRole.Lecturer);
        var secretary = await Login(UserRole.Lecturer);
        var other = await Login(UserRole.Lecturer);
        var rep = await Login(UserRole.Student);
        var partner = await Login(UserRole.Student);

        var created = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", staff,
            new { name = $"Đợt hội đồng {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "K1" }));
        var roundId = created.GetProperty("data").GetProperty("id").GetGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        string[] keys = ["topicSubmission", "topicRegistration", "outline", "midterm", "final", "reviewSchedule", "defenseSchedule", "grading", "finalize"];
        var milestones = keys.Select((key, i) => new
        {
            key,
            startDate = (i == 0 ? today.AddDays(-1) : i == 6 ? today.AddDays(18) : i > 6 ? today.AddDays(600 + i * 3) : today.AddDays(i * 3)).ToString("yyyy-MM-dd"),
            endDate = (i == 0 ? today.AddDays(1) : i == 6 ? today.AddDays(600) : i > 6 ? today.AddDays(600 + i * 3 + 2) : today.AddDays(i * 3 + 2)).ToString("yyyy-MM-dd"),
            notifyAudience = "Tất cả",
            allowLate = key is "outline" or "midterm" or "final" or "finalize" ? (bool?)false : null
        }).ToList();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/rounds/{roundId}/milestones", staff, new { milestones })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/lecturers", staff,
            new { codes = new[] { supervisor.Code, chair.Code, secretary.Code, other.Code } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/students", staff,
            new { codes = new[] { rep.Code, partner.Code } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/open", staff)).StatusCode);

        var topic = await ReadJson(await Send(HttpMethod.Post, "/api/topics", supervisor,
            new { roundId, title = "Hệ thống lịch bảo vệ", field = "CNPM", description = "Mô tả" }));
        var topicId = topic.GetProperty("data").GetProperty("id").GetGuid();
        await _factory.EndSubmission(roundId);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", rep,
            new { memberCodes = new[] { partner.Code } })).StatusCode);
        await _factory.Db(async db =>
        {
            var row = await db.ThesisTopics.SingleAsync(t => t.Id == topicId);
            row.OutlineApprovedAt = DateTime.UtcNow;
            row.OutlineApprovedById = supervisor.Id;
            if (finalReport)
            {
                db.TopicSubmissions.Add(new Backend.Domain.Entities.TopicSubmission
                {
                    TopicId = topicId, Kind = Backend.Domain.Entities.SubmissionKind.Final, VersionNo = 1,
                    ObjectKey = $"k/{topicId}/final.pdf", FileName = "final.pdf", SizeBytes = 1024,
                    SubmittedById = rep.Id
                });
            }
            await db.SaveChangesAsync();
        });
        // Ngày riêng trong mốc 7 để các test dùng chung database không trùng phòng/giảng viên với nhau (PDR-085, B06).
        var day = today.AddDays(18 + Random.Shared.Next(0, 580)).ToString("yyyy-MM-dd");
        return new Setup(staff, supervisor, chair, secretary, other, rep, roundId, topicId, day);
    }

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
        if (body is not null) request.Content = JsonContent.Create(body);
        return await Client().SendAsync(request);
    }

    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
