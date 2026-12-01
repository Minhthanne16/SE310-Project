using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Backend.Tests;

internal static class TestHostExtensions
{
    // Chỉ gỡ tác vụ nền của API; dịch vụ nền của ASP.NET (máy chủ test) giữ nguyên.
    public static IServiceCollection RemoveBackgroundJobs(this IServiceCollection services)
    {
        var jobs = services.Where(d => d.ServiceType == typeof(IHostedService)
            && d.ImplementationType?.Assembly == typeof(Program).Assembly).ToList();
        foreach (var job in jobs) services.Remove(job);
        return services;
    }
}
