using Backend.Application.Auth;
using Backend.Application.Common;
using Backend.Application.Notifications;
using Backend.Application.Topics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Notifications;

// Chuông thông báo: người nhận luôn lấy từ phiên đăng nhập, không nhận id người dùng từ client.
[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController(ISender sender) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<NotificationDto>>>> Mine(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ListMyNotificationsQuery(CurrentUserId), cancellationToken));

    [HttpPost("read")]
    public async Task<ActionResult<ApiResponse<int>>> MarkRead(MarkNotificationsReadDto dto, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new MarkNotificationsReadCommand(CurrentUserId, dto.Ids), cancellationToken));

    // Gửi thủ công (P08-S01): Giáo vụ theo phạm vi đợt, giảng viên cho nhóm mình hướng dẫn.
    [HttpPost("posts")]
    [Authorize(Roles = $"{AppRoles.AcademicAffairs},{AppRoles.Lecturer}")]
    public async Task<ActionResult<ApiResponse<NoticeDto>>> Send(SendNoticeDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new SendNoticeCommand(CurrentUserId, User.IsInRole(AppRoles.AcademicAffairs), dto), cancellationToken));

    // Bảng thông báo của một đợt: bài người xem nhận được và bài mình gửi chưa ẩn. source = all | giaovu | mine.
    [HttpGet("posts")]
    public async Task<ActionResult<ApiResponse<NoticePageDto>>> Posts([FromQuery] Guid roundId, [FromQuery] string? source,
        [FromQuery] string? search, [FromQuery] int? limit, [FromQuery] int? offset, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListNoticesQuery(CurrentUserId, User.IsInRole(AppRoles.AcademicAffairs), roundId, source, search, limit, offset),
            cancellationToken));

    // PDR-038: chỉ ẩn khỏi "Tôi đã gửi" của chính người gửi; người nhận vẫn thấy.
    [HttpPost("posts/{id:guid}/hide")]
    [Authorize(Roles = $"{AppRoles.AcademicAffairs},{AppRoles.Lecturer}")]
    public async Task<ActionResult<ApiResponse<bool>>> Hide(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new HideNoticeCommand(CurrentUserId, id), cancellationToken));

    // Tab Thông báo của Không gian đề tài: bài gửi tới nhóm của đề tài.
    [HttpGet("~/api/topics/{id:guid}/notices")]
    public async Task<ActionResult<ApiResponse<List<NoticeDto>>>> TopicNotices(Guid id, CancellationToken cancellationToken)
    {
        var role = User.IsInRole(AppRoles.AcademicAffairs) ? ViewerRole.AcademicAffairs
            : User.IsInRole(AppRoles.Lecturer) ? ViewerRole.Lecturer : ViewerRole.Student;
        return ToAction(await sender.Send(new ListTopicNoticesQuery(CurrentUserId, role, id), cancellationToken));
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value);

    private ActionResult<ApiResponse<T>> ToAction<T>(TopicResult<T> result) => result.Status switch
    {
        TopicResultStatus.Ok => Ok(result.Response),
        TopicResultStatus.NotFound => NotFound(result.Response),
        TopicResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result.Response),
        TopicResultStatus.Invalid => BadRequest(result.Response),
        _ => Conflict(result.Response)
    };
}
