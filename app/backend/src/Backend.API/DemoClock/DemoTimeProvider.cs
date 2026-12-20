using System.Text.Json;

namespace Backend.API.DemoClock;

// Giờ giả lập để demo các mốc (chỉ chạy ở Development, xem DemoClockSetup).
// Chỉ lưu NGÀY giả theo giờ Việt Nam và giữ cố định: qua nửa đêm thật hay mở lại hôm khác thì ngày giả vẫn
// vậy. Giờ trong ngày vẫn chạy theo đồng hồ thật nên đếm ngược, hạn token... bình thường.
public sealed class DemoTimeProvider : TimeProvider
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private readonly TimeProvider _real;
    private readonly string _stateFile;
    private readonly Lock _gate = new();

    public DemoTimeProvider(TimeProvider real, string stateFile, DateOnly defaultDate)
    {
        _real = real;
        _stateFile = stateFile;
        // Chưa có file: dùng ngày mặc định. File ghi date = null: đang ở giờ thật.
        var date = defaultDate as DateOnly?;
        try
        {
            if (File.Exists(stateFile))
                date = JsonSerializer.Deserialize<State>(File.ReadAllText(stateFile))?.Date;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // File hỏng thì quay về ngày mặc định.
        }
        Date = date;
    }

    // Ngày giả đang dùng; null = giờ thật.
    public DateOnly? Date { get; private set; }

    public override DateTimeOffset GetUtcNow()
    {
        var real = _real.GetUtcNow();
        if (Date is not { } date) return real;
        var timeOfDay = TimeOnly.FromDateTime(real.ToOffset(VietnamOffset).DateTime);
        return new DateTimeOffset(date.ToDateTime(timeOfDay), VietnamOffset).ToUniversalTime();
    }

    public void SetDate(DateOnly? date)
    {
        lock (_gate)
        {
            Date = date;
            Directory.CreateDirectory(Path.GetDirectoryName(_stateFile)!);
            File.WriteAllText(_stateFile, JsonSerializer.Serialize(new State(date)));
        }
    }

    private sealed record State(DateOnly? Date);
}
