using Backend.Infrastructure.Data;

namespace Backend.API.DemoClock;

// Giữ đồng hồ giả (null khi tắt) vì DI không đăng ký được giá trị null.
public sealed record DemoClockHolder(DemoTimeProvider? Clock);

public static class DemoClockSetup
{
    public const string SectionName = "DemoClock";

    // Giờ giả lập và đợt demo chỉ cho máy dev với DB local: không bao giờ chạy trên production hay Neon.
    public static void EnsureLocalDevelopment(IHostEnvironment environment, IConfiguration configuration, string feature)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException($"{feature} chỉ được bật khi ASPNETCORE_ENVIRONMENT=Development.");
        if ((configuration.GetConnectionString("DefaultConnection") ?? string.Empty).Contains("neon.tech", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{feature} không được bật khi dùng database Neon. Chạy chay-du-an.bat ở chế độ docker hoặc dev.");
    }

    // Tắt (mặc định): không đăng ký gì, hệ thống dùng TimeProvider.System và /api/demo/clock trả 404.
    // Đọc cấu hình lúc dựng dịch vụ (không phải lúc đăng ký) để nhận đủ nguồn cấu hình, kể cả của test host.
    public static IServiceCollection AddDemoClock(this IServiceCollection services)
    {
        services.AddSingleton<JobWakeup>();
        // Đăng ký trước AddApplicationServices/AddJwtCookieAuthentication (chúng dùng TryAdd).
        services.AddSingleton(provider => new DemoClockHolder(CreateClock(provider)));
        services.AddSingleton<TimeProvider>(provider => (TimeProvider?)provider.GetRequiredService<DemoClockHolder>().Clock ?? TimeProvider.System);
        // Tắt thì là interceptor rỗng.
        services.AddSingleton<Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor>(provider =>
            provider.GetRequiredService<DemoClockHolder>().Clock is { } clock
                ? new Backend.Infrastructure.Data.DemoCreatedAtInterceptor(clock)
                : new Backend.Infrastructure.Data.NoopInterceptor());
        return services;
    }

    private static DemoTimeProvider? CreateClock(IServiceProvider provider)
    {
        var configuration = provider.GetRequiredService<IConfiguration>();
        var section = configuration.GetSection(SectionName);
        if (!section.GetValue<bool>("Enabled")) return null;
        EnsureLocalDevelopment(provider.GetRequiredService<IHostEnvironment>(), configuration, "DemoClock");

        var stateFile = section["StateFile"] is { Length: > 0 } path ? path
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "qlkltn", "demo-clock.json");
        var defaultDate = DateOnly.TryParse(section["DefaultDate"], out var parsed) ? parsed : DemoRoundSeeder.StartDate;
        return new DemoTimeProvider(TimeProvider.System, stateFile, defaultDate);
    }
}
