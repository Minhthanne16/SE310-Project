using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Backend.Tests;

// D07 (G8.3): truy cập ngang theo đối tượng. Người đúng vai trò nhưng ngoài đề tài không đọc, không sửa được gì.
public sealed class ObjectAccessTests : IClassFixture<TopicApiTests.Factory>
{
    private const string CookieName = "qlkltn_access";
    private readonly TopicApiTests.Factory _factory;

    public ObjectAccessTests(TopicApiTests.Factory factory) => _factory = factory;

    private sealed record Account(string Cookie, Guid Id, string Code, string Email);

    private sealed record Setup(Account Staff, Account Supervisor, Account Reviewer, Account Other, Account Rep, Guid RoundId, Guid TopicId, Guid LeafId);

    [Fact]
    public async Task OutsidersCannotReadOrChangeATopicTheyDoNotBelongTo()
    {
        var s = await Prepare();
        var outsiderStudent = await Login(UserRole.Student);
        var sameRoundStudent = await Login(UserRole.Student);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, $"/api/rounds/{s.RoundId}/students", s.Staff,
            new { codes = new[] { sameRoundStudent.Code } })).StatusCode);
        var file = await Upload($"/api/topics/{s.TopicId}/submissions", s.Rep, "midterm");
        Assert.True(file.IsSuccessStatusCode, await file.Content.ReadAsStringAsync());
        var submissionId = Guid.Empty;
        await _factory.Db(async db => submissionId = (await db.TopicSubmissions.SingleAsync(x => x.TopicId == s.TopicId)).Id);

        // s.Other là giảng viên trong cùng đợt nhưng không hướng dẫn, phản biện hay ngồi hội đồng của đề tài.
        var leaked = new List<string>();
        foreach (var (who, name) in new[] { (outsiderStudent, "SV ngoài đợt"), (sameRoundStudent, "SV cùng đợt, khác nhóm"), (s.Other, "GV ngoài đề tài") })
        {
            var topic = t(s);
            foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
            {
                (HttpMethod.Get, $"{topic}/outline", null),
                (HttpMethod.Get, $"{topic}/submissions", null),
                (HttpMethod.Get, $"/api/submissions/{submissionId}/file", null),
                (HttpMethod.Get, $"{topic}/results", null),
                (HttpMethod.Get, $"{topic}/score-sheets", null),
                (HttpMethod.Get, $"{topic}/supervision", null),
                (HttpMethod.Get, $"{topic}/notices", null),
                (HttpMethod.Post, $"{topic}/seen", null),
                (HttpMethod.Put, $"{topic}/submissions/{submissionId}/comment", new { comment = "x" }),
                (HttpMethod.Post, $"{topic}/submissions/requests", new { kind = "midterm", content = "x" }),
                (HttpMethod.Post, $"{topic}/outline/requests", new { content = "x" }),
                (HttpMethod.Post, $"{topic}/outline/approve", new { submissionId }),
                (HttpMethod.Post, $"{topic}/thesis/lock", new { submissionId }),
                (HttpMethod.Put, $"{topic}/score-sheets/{s.Rep.Id}/Supervisor", new { version = (int?)null, items = new[] { new { itemId = s.LeafId, score = 1m } } }),
                (HttpMethod.Put, topic, new { title = "Đổi trái phép", field = "x", description = "x" }),
                (HttpMethod.Delete, topic, null)
            })
            {
                var response = await Send(method, url, who, body);
                if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
                    leaked.Add($"{name}: {method} {url.Replace(s.TopicId.ToString(), "{topic}")} → {(int)response.StatusCode}");
            }
            var upload = await Upload($"{t(s)}/submissions", who, "midterm");
            if (upload.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
                leaked.Add($"{name}: nộp tệp → {(int)upload.StatusCode}");
        }

        Assert.Empty(leaked);
        await _factory.Db(async db =>
        {
            Assert.Equal("Hệ thống gợi ý", (await db.ThesisTopics.SingleAsync(x => x.Id == s.TopicId)).Title);
            Assert.Equal(1, await db.TopicSubmissions.CountAsync(x => x.TopicId == s.TopicId));
        });
    }

    // GV chỉ được giao phản biện: được xem để chấm, không được làm việc của GVHD hay của Hội đồng.
    [Fact]
    public async Task AReviewerCannotDoSupervisorOrCouncilWork()
    {
        var s = await Prepare();
        await _factory.Db(async db =>
        {
            (await db.ThesisTopics.SingleAsync(x => x.Id == s.TopicId)).ReviewerId = s.Reviewer.Id;
            await db.SaveChangesAsync();
        });
        var topic = t(s);
        var allowed = new List<string>();
        object Sheet() => new { version = (int?)null, items = new[] { new { itemId = s.LeafId, score = 1m } } };
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"{topic}/supervision", null),
            (HttpMethod.Post, $"{topic}/seen", null),
            (HttpMethod.Post, $"{topic}/outline/requests", new { content = "x" }),
            (HttpMethod.Post, $"{topic}/submissions/requests", new { kind = "midterm", content = "x" }),
            (HttpMethod.Put, $"{topic}/score-sheets/{s.Rep.Id}/Supervisor", Sheet()),
            (HttpMethod.Put, $"{topic}/score-sheets/{s.Rep.Id}/Chair", Sheet()),
            (HttpMethod.Put, $"{topic}/score-sheets/{s.Rep.Id}/Secretary", Sheet()),
            (HttpMethod.Put, topic, new { title = "Đổi trái phép", field = "x", description = "x" }),
            (HttpMethod.Delete, topic, null)
        })
        {
            var response = await Send(method, url, s.Reviewer, body);
            if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
                allowed.Add($"{method} {url.Replace(s.TopicId.ToString(), "{topic}")} → {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }

        Assert.Empty(allowed);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"{topic}/results", s.Reviewer)).StatusCode);
    }

    // GV chỉ ngồi Hội đồng (Chủ tịch hoặc Thư ký): không làm việc của GVHD hay GVPB.
    [Fact]
    public async Task ACouncilMemberCannotDoSupervisorOrReviewerWork()
    {
        var s = await Prepare();
        var secretary = await Login(UserRole.Lecturer);
        await _factory.Db(async db =>
        {
            var council = new DefenseCouncil
            {
                RoundId = s.RoundId, Name = $"HĐ {Guid.NewGuid():N}", ChairId = s.Other.Id, SecretaryId = secretary.Id,
                DefenseDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), Room = "B1", NormalizedRoom = "b1",
                Status = CouncilStatus.Published
            };
            db.DefenseCouncils.Add(council);
            db.DefenseSlots.Add(new DefenseSlot
            {
                CouncilId = council.Id, TopicId = s.TopicId, Order = 1, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(8, 45)
            });
            await db.SaveChangesAsync();
        });
        var topic = t(s);
        var allowed = new List<string>();
        foreach (var who in new[] { s.Other, secretary })
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"{topic}/supervision", null),
            (HttpMethod.Post, $"{topic}/outline/requests", new { content = "x" }),
            (HttpMethod.Post, $"{topic}/submissions/requests", new { kind = "midterm", content = "x" }),
            (HttpMethod.Put, $"{topic}/score-sheets/{s.Rep.Id}/Supervisor", new { version = (int?)null, items = new[] { new { itemId = s.LeafId, score = 1m } } }),
            (HttpMethod.Put, $"{topic}/score-sheets/{s.Rep.Id}/Reviewer", new { version = (int?)null, items = new[] { new { itemId = s.LeafId, score = 1m } } }),
            (HttpMethod.Put, topic, new { title = "Đổi trái phép", field = "x", description = "x" }),
            (HttpMethod.Delete, topic, null)
        })
        {
            var response = await Send(method, url, who, body);
            if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
                allowed.Add($"{method} {url.Replace(s.TopicId.ToString(), "{topic}")} → {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }

        Assert.Empty(allowed);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"{topic}/results", secretary)).StatusCode);
    }

    private static string t(Setup s) => $"/api/topics/{s.TopicId}";

    private async Task<HttpResponseMessage> Upload(string url, Account who, string kind)
    {
        var form = new MultipartFormDataContent();
        var pdf = new ByteArrayContent("%PDF-1.7\n1 0 obj\nendobj\nstartxref\n9\n%%EOF"u8.ToArray());
        pdf.Headers.ContentType = new("application/pdf");
        form.Add(pdf, "file", "bao-cao.pdf");
        form.Add(new StringContent(kind), "kind");
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.Add("Cookie", $"{CookieName}={who.Cookie}");
        return await Client().SendAsync(request);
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
