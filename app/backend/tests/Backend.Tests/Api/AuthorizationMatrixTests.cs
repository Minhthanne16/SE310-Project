using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Backend.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// D07: quét mọi endpoint của controller, nên endpoint mới quên khai quyền sẽ làm test đỏ.
// Chỉ kiểm lớp route × vai trò; quyền theo đối tượng (khác đợt, khác nhóm) nằm ở test của từng handler.
public sealed class AuthorizationMatrixTests : IClassFixture<RoundApiTests.Factory>
{
    private readonly RoundApiTests.Factory _factory;

    public AuthorizationMatrixTests(RoundApiTests.Factory factory) => _factory = factory;

    private static readonly string[] Anonymous =
    [
        "GET api/topics/archive", // PDR-081: trang chủ công khai
        "GET api/demo/clock", // Giờ giả lập (chỉ dev): ai cũng đọc được; tắt thì 404
        "POST api/Auth/forgot-password", "POST api/Auth/login", "POST api/Auth/logout",
        "POST api/Auth/reset-password", "POST api/Auth/reset-password/check"
    ];

    // Chỉ đòi đăng nhập, không giới hạn vai trò: quyền theo đối tượng phải do handler kiểm.
    private static readonly string[] AnyRole =
    [
        "DELETE api/demo/clock", "PUT api/demo/clock", // Giờ giả lập (chỉ dev): mọi tài khoản đăng nhập đổi được
        "DELETE api/profile/avatar", "GET api/Auth/me", "GET api/notifications/me", "GET api/notifications/posts",
        "GET api/profile", "GET api/profile/avatar", "GET api/topics/{}/notices", "GET api/topics/{}/score-sheets",
        "POST api/Auth/activation-code", "POST api/Auth/change-initial-password", "POST api/Auth/change-password",
        "POST api/notifications/read", "PUT api/profile", "PUT api/profile/avatar"
    ];

    private sealed record Route(string Method, string Template, string[]? Roles, bool AllowsAnonymous)
    {
        public string Name => $"{Method} {Regex.Replace(Template, @"\{[^}]+\}", "{}")}";
        public string Url => "/" + Regex.Replace(Template, @"\{[^}]+\}", m =>
            m.Value.Contains("guid") || m.Value.Contains("Id") ? Guid.NewGuid().ToString() : "students");
    }

    private List<Route> Routes() => _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
        .OfType<RouteEndpoint>()
        .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly == typeof(Program).Assembly)
        .Select(e =>
        {
            // Nhiều [Authorize] chồng nhau: phải thỏa tất cả, nên vai trò được phép là phần giao.
            var restrictions = e.Metadata.GetOrderedMetadata<IAuthorizeData>().Where(a => a.Roles is not null)
                .Select(a => a.Roles!.Split(',', StringSplitOptions.TrimEntries)).ToList();
            return new Route(
                e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single(),
                e.RoutePattern.RawText!.TrimStart('/'),
                restrictions.Count == 0 ? null : restrictions.Aggregate((a, b) => a.Intersect(b).ToArray()),
                e.Metadata.GetMetadata<IAllowAnonymous>() is not null);
        }).ToList();

    // Kho lưu trữ công khai bị giới hạn 60 lượt/phút/IP: lượt thứ 61 nhận 429.
    [Fact]
    public async Task PublicArchiveIsRateLimitedPerIp()
    {
        using var client = _factory.WithWebHostBuilder(_ => { }).CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var codes = new List<System.Net.HttpStatusCode>();
        for (var i = 0; i < 61; i++) codes.Add((await client.GetAsync("/api/topics/archive")).StatusCode);
        Assert.All(codes.Take(60), c => Assert.NotEqual(System.Net.HttpStatusCode.TooManyRequests, c));
        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, codes[60]);
    }

    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    // Endpoint nhận tệp trả 415 cho thân JSON ngay ở định tuyến, trước khi kiểm quyền; gửi lại dạng multipart.
    private static async Task<HttpResponseMessage> Send(HttpClient client, Route route, string? cookie)
    {
        var response = await client.SendAsync(Request(route, cookie, multipart: false));
        return response.StatusCode == HttpStatusCode.UnsupportedMediaType
            ? await client.SendAsync(Request(route, cookie, multipart: true))
            : response;
    }

    private static HttpRequestMessage Request(Route route, string? cookie, bool multipart)
    {
        var request = new HttpRequestMessage(new HttpMethod(route.Method), route.Url);
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        if (route.Method is "POST" or "PUT" or "PATCH") request.Content = multipart
            ? new MultipartFormDataContent { { new ByteArrayContent([1]), "file", "a.pdf" } }
            : JsonContent.Create(new { });
        return request;
    }

    [Fact]
    public async Task OnlyTheListedRoutesAreOpenToAnonymousOrToEveryRole()
    {
        var routes = Routes();
        Assert.True(routes.Count > 100);
        Assert.Equal(Anonymous.Order(StringComparer.Ordinal),
            routes.Where(r => r.AllowsAnonymous).Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.Equal(AnyRole.Order(StringComparer.Ordinal),
            routes.Where(r => !r.AllowsAnonymous && r.Roles is null).Select(r => r.Name).Order(StringComparer.Ordinal));

        var client = Client();
        var leaks = new List<string>();
        foreach (var route in routes.Where(r => !r.AllowsAnonymous))
        {
            var response = await Send(client, route, null);
            if (response.StatusCode != HttpStatusCode.Unauthorized) leaks.Add($"{route.Name} → {(int)response.StatusCode}");
        }
        Assert.Empty(leaks);
    }

    [Theory]
    [InlineData(UserRole.Student, "Student")]
    [InlineData(UserRole.Lecturer, "Lecturer")]
    [InlineData(UserRole.AcademicAffairs, "AcademicAffairs")]
    public async Task EveryRouteRefusesARoleItDoesNotList(UserRole role, string claim)
    {
        var client = Client();
        var email = _factory.Users.Add(role, "matkhau123", mustChange: false, code: null);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "matkhau123" });
        login.EnsureSuccessStatusCode();
        var cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        var denied = Routes().Where(r => r.Roles is { } roles && !roles.Contains(claim)).ToList();
        Assert.NotEmpty(denied);
        var leaks = new List<string>();
        foreach (var route in denied)
        {
            var response = await Send(client, route, cookie);
            if (response.StatusCode != HttpStatusCode.Forbidden) leaks.Add($"{route.Name} → {(int)response.StatusCode}");
        }
        Assert.Empty(leaks);
    }
}
