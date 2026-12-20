using Backend.Application.Rounds;
using MediatR;

namespace Backend.API;

// Nhắc trước hạn theo mốc (PDR-077). Chạy lặp an toàn vì dấu đã nhắc được lưu ở database.
public sealed class MilestoneReminderJob(IServiceScopeFactory scopes, JobWakeup wakeup, ILogger<MilestoneReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var count = await scope.ServiceProvider.GetRequiredService<ISender>()
                    .Send(new SendDueMilestoneRemindersCommand(), stoppingToken);
                if (count > 0) logger.LogInformation("Sent {Count} milestone reminders", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogError(error, "Milestone reminder job failed"); }
            await wakeup.DelayAsync(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
