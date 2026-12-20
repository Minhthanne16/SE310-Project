namespace Backend.API;

// Cho các job nền chạy ngay thay vì chờ hết lượt (dùng khi đổi giờ giả lập).
public sealed class JobWakeup
{
    private CancellationTokenSource _wake = new();

    public void Wake() => Interlocked.Exchange(ref _wake, new CancellationTokenSource()).Cancel();

    public async Task DelayAsync(TimeSpan delay, CancellationToken stoppingToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, Volatile.Read(ref _wake).Token);
        try { await Task.Delay(delay, linked.Token); }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
    }
}
