namespace Backend.API.DemoClock;

// Giờ giả lập để demo các mốc (chỉ chạy ở Development, xem DemoClockSetup).
// Chỉ giữ NGÀY giả theo giờ Việt Nam và cố định: qua nửa đêm thật thì ngày giả vẫn vậy. Không lưu ra file: khởi động
// lại là về ngày mặc định, cùng lúc đợt demo được dựng lại (DemoRoundSeeder).
// Giờ trong ngày vẫn chạy theo đồng hồ thật nên đếm ngược, hạn token... bình thường.
public sealed class DemoTimeProvider(TimeProvider real, DateOnly defaultDate) : TimeProvider
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    // Ngày giả đang dùng; null = giờ thật.
    public DateOnly? Date { get; private set; } = defaultDate;

    public override DateTimeOffset GetUtcNow()
    {
        var now = real.GetUtcNow();
        if (Date is not { } date) return now;
        var timeOfDay = TimeOnly.FromDateTime(now.ToOffset(VietnamOffset).DateTime);
        return new DateTimeOffset(date.ToDateTime(timeOfDay), VietnamOffset).ToUniversalTime();
    }

    public void SetDate(DateOnly? date) => Date = date;
}
