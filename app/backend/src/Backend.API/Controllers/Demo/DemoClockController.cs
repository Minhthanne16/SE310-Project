using Backend.API.DemoClock;
using Backend.Application.Common;
using Backend.Application.Rounds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Demo;

public sealed record DemoClockDto(string? Date, string Today, DateTimeOffset Now);

public sealed record SetDemoClockDto(string? Date);

// Giờ giả lập (chỉ dev). Tắt thì mọi route trả 404 nên frontend biết là đang dùng giờ thật.
// Đọc giờ: ai cũng được (kể cả trang công khai). Đổi giờ: mọi tài khoản đã đăng nhập (Giáo vụ, giảng viên, sinh viên) để một người
// demo không phải đổi tài khoản. Giờ là chung cho cả hệ thống; tính năng chỉ chạy ở dev nên không cần phân quyền chặt.
[ApiController]
[Route("api/demo/clock")]
public sealed class DemoClockController(IServiceProvider services) : ControllerBase
{
    private DemoTimeProvider? Clock => services.GetRequiredService<DemoClockHolder>().Clock;

    [HttpGet]
    [AllowAnonymous]
    public ActionResult<ApiResponse<DemoClockDto>> Get() =>
        Clock is { } clock ? Ok(ApiResponse<DemoClockDto>.Ok(ToDto(clock))) : NotFound();

    [HttpPut]
    [Authorize]
    public ActionResult<ApiResponse<DemoClockDto>> Set(SetDemoClockDto dto)
    {
        if (Clock is not { } clock) return NotFound();
        if (!DateOnly.TryParseExact(dto.Date, "yyyy-MM-dd", out var date))
            return BadRequest(ApiResponse<DemoClockDto>.Fail("Ngày không hợp lệ (yyyy-MM-dd)."));
        return Changed(clock, date);
    }

    // Về giờ thật.
    [HttpDelete]
    [Authorize]
    public ActionResult<ApiResponse<DemoClockDto>> Reset() => Clock is { } clock ? Changed(clock, null) : NotFound();

    private ActionResult<ApiResponse<DemoClockDto>> Changed(DemoTimeProvider clock, DateOnly? date)
    {
        clock.SetDate(date);
        // Nhắc hạn, hết hạn giữ chỗ, chốt kết quả chạy ngay theo ngày mới.
        services.GetRequiredService<JobWakeup>().Wake();
        return Ok(ApiResponse<DemoClockDto>.Ok(ToDto(clock), date is null ? "Đã về giờ thật" : "Đã đổi ngày giả lập"));
    }

    private static DemoClockDto ToDto(DemoTimeProvider clock) => new(
        clock.Date?.ToString("yyyy-MM-dd"), RoundRules.TodayVietnam(clock).ToString("yyyy-MM-dd"),
        clock.GetUtcNow());
}
