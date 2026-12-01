using Backend.Application.Auth;
using Backend.Application.Common;
using Backend.Application.Evaluations;
using Backend.Application.Topics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Evaluations;

// Kết quả theo cả nhóm đề tài (P07-S03; PDR-005/049/066): Giáo vụ xác nhận, hủy xác nhận, công bố, nhắc lệch điểm;
// sinh viên xem điểm của chính mình sau khi công bố.
[ApiController]
[Route("api/topics")]
[Authorize]
public sealed class ResultsController(ISender sender) : ControllerBase
{
    // Lô: 200 kèm kết quả từng đề tài, kể cả đề tài bị bỏ qua.
    [HttpPost("results/confirm")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>> Confirm(ResultIdsDto dto, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ConfirmResultsCommand(CurrentUserId, dto.TopicIds), cancellationToken));

    [HttpPost("results/publish")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>> Publish(ResultIdsDto dto, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublishResultsCommand(CurrentUserId, dto.TopicIds), cancellationToken));

    [HttpPost("{id:guid}/results/unconfirm")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<ResultOutcomeDto>>> Unconfirm(Guid id, UnconfirmResultDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UnconfirmResultCommand(CurrentUserId, id, dto.Reason), cancellationToken));

    [HttpPost("{id:guid}/deviation-reminders")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<ResultOutcomeDto>>> Remind(Guid id, DeviationReminderDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RemindDeviationCommand(CurrentUserId, id, dto.Message), cancellationToken));

    [HttpGet("{id:guid}/results/mine")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<MyResultDto>>> Mine(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetMyResultQuery(CurrentUserId, id), cancellationToken));

    private Guid CurrentUserId => Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value);

    private ActionResult ToAction<T>(TopicResult<T> result) => result.Status switch
    {
        TopicResultStatus.Ok => Ok(result.Response),
        TopicResultStatus.NotFound => NotFound(result.Response),
        _ => Conflict(result.Response)
    };
}
