using Backend.API.Authentication;
using Backend.API.DemoClock;
using Backend.API.Middlewares;
using Backend.Application;
using Backend.Infrastructure;
using Backend.Infrastructure.Data;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Giờ giả lập chỉ ở dev (DemoClock:Enabled); phải đứng trước các dịch vụ dùng TimeProvider.
builder.Services.AddDemoClock();

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddHostedService<Backend.API.ThesisFinalizationJob>();
builder.Services.AddHostedService<Backend.API.MilestoneReminderJob>();
builder.Services.AddHostedService<Backend.API.ReservationExpiryJob>();
builder.Services.AddControllers();
// Endpoint kho lưu trữ công khai (không đăng nhập): giới hạn theo IP để tránh quét hàng loạt.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("public-archive", http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddOpenApi();
builder.Services.AddJwtCookieAuthentication(builder.Configuration);
// Chỉ đọc X-Forwarded-For khi request đến từ proxy được khai báo tin cậy (PDR-044: nguồn
// không lấy từ giá trị khách tự khai). Mặc định không tin ai: nguồn là IP kết nối trực tiếp.
// Next.js dev server giữ nguyên X-Forwarded-For của trình duyệt nên không được khai ở đây.
var trustedProxies = (builder.Configuration["ForwardedHeaders:TrustedProxies"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
    foreach (var entry in trustedProxies)
    {
        if (entry.Contains('/')) options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(entry));
        else options.KnownProxies.Add(System.Net.IPAddress.Parse(entry));
    }
});
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(builder.Configuration["FrontendOrigin"] ?? "http://localhost:3000")
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
// Dựng đồng hồ ngay khi khởi động để cấu hình giờ giả lập sai (production, Neon) làm API dừng, không đợi request đầu tiên.
_ = app.Services.GetRequiredService<TimeProvider>();

if (trustedProxies.Length > 0) app.UseForwardedHeaders();
app.UseMiddleware<GlobalExceptionMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

if (app.Configuration.GetValue<bool>("InitializeDatabase"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}
if (app.Configuration["Bootstrap:StaffEmail"] is { Length: > 0 } staffEmail)
{
    var boot = app.Configuration.GetSection("Bootstrap");
    await DataSeeder.EnsureInitialStaffAsync(app.Services, boot["StaffCode"] ?? "GVU0001",
        boot["StaffFullName"] ?? "Giáo vụ", staffEmail, boot["StaffPassword"] ?? string.Empty);
}
if (app.Configuration.GetValue<bool>("SeedDevelopmentUsers"))
{
    // Tài khoản mẫu có mật khẩu bằng mã người dùng: tuyệt đối không bật khi triển khai thật.
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("SeedDevelopmentUsers chỉ được bật khi ASPNETCORE_ENVIRONMENT=Development.");
    await DataSeeder.SeedDevelopmentUsersAsync(app.Services);
}
if (app.Configuration.GetValue<bool>("SeedDemoRound"))
{
    DemoClockSetup.EnsureLocalDevelopment(app.Environment, app.Configuration, "SeedDemoRound");
    await DemoRoundSeeder.SeedAsync(app.Services);
}

app.Run();

public partial class Program { }
