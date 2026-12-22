using Backend.Application.Topics;
using MediatR;

namespace Backend.API;

// Giữ chỗ hết hạn (PDR-068, P9c) và đóng đăng ký (PDR-064): quét 5 phút một lần. Mọi truy vấn đã tính lười nên trễ vài phút không đổi kết quả;
// job chỉ ghi lại trạng thái, lịch sử và báo Giảng viên.
public sealed class ReservationExpiryJob(IServiceScopeFactory scopes, JobWakeup wakeup, ILogger<ReservationExpiryJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var count = await sender.Send(new ExpireReservationsCommand(), stoppingToken);
                if (count > 0) logger.LogInformation("Expired {Count} topic reservations", count);
                // PDR-064: đóng đăng ký lưu trạng thái đề tài/đề xuất, không cần có người truy cập.
                var closed = await sender.Send(new CloseRegistrationsCommand(), stoppingToken);
                if (closed > 0) logger.LogInformation("Closed registration for {Count} topics", closed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogError(error, "Reservation expiry job failed"); }
            await wakeup.DelayAsync(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
