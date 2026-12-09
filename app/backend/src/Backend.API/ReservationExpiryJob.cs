using Backend.Application.Topics;
using MediatR;

namespace Backend.API;

// Giữ chỗ hết hạn (PDR-068, P9c): quét 5 phút một lần. Mọi truy vấn đã tính lười nên trễ vài phút không đổi kết quả;
// job chỉ ghi lại trạng thái, lịch sử và báo Giảng viên.
public sealed class ReservationExpiryJob(IServiceScopeFactory scopes, ILogger<ReservationExpiryJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var count = await scope.ServiceProvider.GetRequiredService<ISender>()
                    .Send(new ExpireReservationsCommand(), stoppingToken);
                if (count > 0) logger.LogInformation("Expired {Count} topic reservations", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogError(error, "Reservation expiry job failed"); }
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
