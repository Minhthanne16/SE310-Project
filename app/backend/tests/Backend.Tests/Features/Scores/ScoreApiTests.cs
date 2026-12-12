using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Backend.Tests;

// Hợp đồng HTTP của kết quả (P07-S02/S03): vai trò, ApiResponse, mã lỗi, JSON trả về. Phiếu P07-S01 lưu qua /score-sheets.
public sealed class ScoreApiTests : IClassFixture<TopicApiTests.Factory>
{
    private const string CookieName = "qlkltn_access";
    private readonly TopicApiTests.Factory _factory;

    public ScoreApiTests(TopicApiTests.Factory factory) => _factory = factory;

    private sealed record Account(string Cookie, Guid Id, string Code, string Email);

    private sealed record Setup(Account Staff, Account Supervisor, Account Reviewer, Account Other, Account Rep, Guid RoundId, Guid TopicId, Guid LeafId);

    [Fact]
    public async Task EndpointsRequireLoginAndTheRightRole()
    {
        var s = await Prepare();
        var ids = new { topicIds = new[] { s.TopicId } };
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/topics/{s.TopicId}/results", null),
            (HttpMethod.Post, "/api/topics/results/confirm", ids),
            (HttpMethod.Post, "/api/topics/results/publish", ids),
            (HttpMethod.Post, "/api/topics/results/remind", ids),
            (HttpMethod.Post, $"/api/topics/{s.TopicId}/results/unconfirm", new { reason = "x" })
        })
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(method, url, null, body)).StatusCode);

        foreach (var url in new[] { "/api/topics/results/confirm", "/api/topics/results/publish", "/api/topics/results/remind" })
            foreach (var who in new[] { s.Supervisor, s.Rep })
            {
                var response = await Send(HttpMethod.Post, url, who, ids);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
                Assert.False((await ReadJson(response)).GetProperty("success").GetBoolean());
            }
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}/results", s.Other)).StatusCode);
    }

    [Fact]
    public async Task SavedSheetShowsInResultsAndStaffSeesBlockersWhileStudentsSeeNothingYet()
    {
        var s = await Prepare();
        var url = $"/api/topics/{s.TopicId}/score-sheets/{s.Rep.Id}/Supervisor";
        var saved = await Send(HttpMethod.Put, url, s.Supervisor, new { version = (int?)null, items = new[] { new { itemId = s.LeafId, score = 8.5m } } });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var result = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}/results", s.Supervisor))).GetProperty("data");
        Assert.Equal("Đang cho điểm", result.GetProperty("status").GetString());
        Assert.Equal(2m, result.GetProperty("config").GetProperty("supervisor").GetDecimal());
        var student = result.GetProperty("students").EnumerateArray().Single(x => x.GetProperty("studentId").GetGuid() == s.Rep.Id);
        Assert.Equal(8.5m, student.GetProperty("scores").GetProperty("CBHD").GetDecimal());
        Assert.Equal(JsonValueKind.Null, student.GetProperty("total").ValueKind);
        Assert.Equal(JsonValueKind.Null, result.GetProperty("confirmBlocker").ValueKind);

        var staff = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}/results", s.Staff))).GetProperty("data");
        Assert.StartsWith("Chưa đủ điểm.", staff.GetProperty("confirmBlocker").GetString());
        var list = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics?roundId={s.RoundId}", s.Staff))).GetProperty("data");
        var row = list.GetProperty("items")[0].GetProperty("scores").EnumerateArray().Single(x => x.GetProperty("studentId").GetGuid() == s.Rep.Id);
        Assert.Equal(8.5m, row.GetProperty("scores").GetProperty("CBHD").GetDecimal());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("scores").GetProperty("CTHĐ").ValueKind);

        var confirm = await Send(HttpMethod.Post, "/api/topics/results/confirm", s.Staff, new { topicIds = new[] { s.TopicId } });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var outcome = (await ReadJson(confirm)).GetProperty("data")[0];
        Assert.False(outcome.GetProperty("ok").GetBoolean());
        Assert.StartsWith("Chưa đủ điểm.", outcome.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/topics/results/confirm", s.Staff, new { topicIds = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/api/topics/{s.TopicId}/results/unconfirm", s.Staff, new { reason = "Sửa" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/api/topics/{s.TopicId}/results/unconfirm", s.Staff, new { reason = "" })).StatusCode);

        var mine = (await ReadJson(await Send(HttpMethod.Get, $"/api/topics/{s.TopicId}/results", s.Rep))).GetProperty("data");
        Assert.Empty(mine.GetProperty("students").EnumerateArray());
    }

    // Đợt đang diễn ra với một đề tài đã có nhóm và đề cương được duyệt (đặt trực tiếp trong database).
    private async Task<Setup> Prepare()
    {
        var staff = await Login(UserRole.AcademicAffairs);
        var supervisor = await Login(UserRole.Lecturer);
        var reviewer = await Login(UserRole.Lecturer);
        var other = await Login(UserRole.Lecturer);
        var rep = await Login(UserRole.Student);
        var partner = await Login(UserRole.Student);

        var created = await ReadJson(await Send(HttpMethod.Post, "/api/rounds", staff,
            new { name = $"Đợt phản biện {Guid.NewGuid():N}", program = "Văn bằng 1", periodLabel = "K1" }));
        var roundId = created.GetProperty("data").GetProperty("id").GetGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        string[] keys = ["topicSubmission", "topicRegistration", "outline", "midterm", "final", "reviewSchedule", "defenseSchedule", "grading", "finalize"];
        var milestones = keys.Select((key, i) => new
        {
            key,
            startDate = (i == 0 ? today.AddDays(-1) : today.AddDays(i * 3)).ToString("yyyy-MM-dd"),
            endDate = (i == 0 ? today.AddDays(1) : today.AddDays(i * 3 + 2)).ToString("yyyy-MM-dd"),
            notifyAudience = "Tất cả",
            allowLate = key is "outline" or "midterm" or "final" ? (bool?)true : null,
            lateEndDate = key is "outline" or "midterm" or "final" ? today.AddDays(i * 3 + 3).ToString("yyyy-MM-dd") : null
        }).ToList();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/rounds/{roundId}/milestones", staff, new { milestones })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/lecturers", staff,
            new { codes = new[] { supervisor.Code, reviewer.Code, other.Code } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/students", staff,
            new { codes = new[] { rep.Code, partner.Code } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/open", staff)).StatusCode);

        var topic = await ReadJson(await Send(HttpMethod.Post, "/api/topics", supervisor,
            new { roundId, title = "Hệ thống gợi ý", field = "CNPM", description = "Mô tả" }));
        var topicId = topic.GetProperty("data").GetProperty("id").GetGuid();
        await _factory.EndSubmission(roundId);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{roundId}/topics/publish", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/topics/{topicId}/registration", rep,
            new { memberCodes = new[] { partner.Code } })).StatusCode);
        var leaf = Guid.Empty;
        await _factory.Db(async db =>
        {
            var row = await db.ThesisTopics.SingleAsync(t => t.Id == topicId);
            row.OutlineApprovedAt = DateTime.UtcNow;
            row.OutlineApprovedById = supervisor.Id;
            // Đặt thẳng giai đoạn thực hiện thay vì chờ hết hạn đăng ký; mẫu một tiêu chí 10 điểm cho cả ba vai trò.
            row.Status = TopicStatus.InProgress;
            var template = new EvaluationTemplate { Name = $"Mẫu {Guid.NewGuid():N}", MaxScore = 10, Status = EvaluationTemplateStatus.Active,
                Criteria = [new EvaluationCriterion { Name = "Tổng", MaxScore = 10,
                    SubCriteria = [new EvaluationSubCriterion { Name = "Tổng", MaxScore = 10 }] }] };
            template.NormalizedName = EvaluationTemplate.NormalizeName(template.Name);
            db.EvaluationTemplates.Add(template);
            foreach (var r in Enum.GetValues<GradingRole>())
                db.EvaluationTemplateAssignments.Add(new EvaluationTemplateAssignment { RoundId = roundId.ToString(), Role = r, TemplateId = template.Id });
            await db.SaveChangesAsync();
            leaf = template.Criteria[0].SubCriteria[0].Id;
        });
        return new Setup(staff, supervisor, reviewer, other, rep, roundId, topicId, leaf);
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
