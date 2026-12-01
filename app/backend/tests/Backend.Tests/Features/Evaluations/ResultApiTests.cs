using System.Net;
using System.Net.Http.Json;
using Backend.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Backend.Tests;

// Quyền HTTP của các endpoint kết quả: chỉ Giáo vụ xử lý, chỉ Sinh viên xem điểm của mình.
public sealed class ResultApiTests : IClassFixture<EvaluationTemplateApiTests.Factory>
{
    private readonly EvaluationTemplateApiTests.Factory _factory;

    public ResultApiTests(EvaluationTemplateApiTests.Factory factory) => _factory = factory;

    [Theory]
    [InlineData("POST", "/api/topics/results/confirm", null, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "/api/topics/results/confirm", UserRole.Lecturer, HttpStatusCode.Forbidden)]
    [InlineData("POST", "/api/topics/results/publish", UserRole.Student, HttpStatusCode.Forbidden)]
    [InlineData("POST", "/api/topics/00000000-0000-0000-0000-000000000001/results/unconfirm", UserRole.Lecturer, HttpStatusCode.Forbidden)]
    [InlineData("POST", "/api/topics/00000000-0000-0000-0000-000000000001/deviation-reminders", UserRole.Student, HttpStatusCode.Forbidden)]
    [InlineData("GET", "/api/topics/00000000-0000-0000-0000-000000000001/results/mine", UserRole.Lecturer, HttpStatusCode.Forbidden)]
    [InlineData("GET", "/api/topics/00000000-0000-0000-0000-000000000001/results/mine", UserRole.AcademicAffairs, HttpStatusCode.Forbidden)]
    public async Task EndpointsAreLimitedToTheirRole(string method, string url, UserRole? role, HttpStatusCode expected)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST") request.Content = JsonContent.Create(new { });
        if (role is { } r)
        {
            var email = _factory.Users.Add(r, "matkhau123", mustChange: false, code: null);
            var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "matkhau123" });
            login.EnsureSuccessStatusCode();
            var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("qlkltn_access="));
            request.Headers.Add("Cookie", cookie[..cookie.IndexOf(';')]);
        }

        Assert.Equal(expected, (await client.SendAsync(request)).StatusCode);
    }
}
