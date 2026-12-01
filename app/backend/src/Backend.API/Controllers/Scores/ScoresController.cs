using Backend.Application.Auth;
using Backend.Application.Common;
using Backend.Application.Scores;
using Backend.Application.Topics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Scores;

// Phiếu điểm, xác nhận và công bố kết quả (P07, PDR-049/050/066, PDR-005/011).
[ApiController]
[Route("api/topics")]
[Authorize]
public sealed class ScoresController(ISender sender) : ControllerBase
{
    // Giáo vụ và người chấm của đề tài xem mọi phiếu; sinh viên chỉ thấy điểm của mình sau công bố.
    [HttpGet("{id:guid}/scores")]
    [Authorize(Roles = $"{AppRoles.AcademicAffairs},{AppRoles.Lecturer},{AppRoles.Student}")]
    public async Task<ActionResult<ApiResponse<TopicScoresDto>>> Get(Guid id, CancellationToken cancellationToken)
    {
        var role = User.IsInRole(AppRoles.AcademicAffairs) ? ViewerRole.AcademicAffairs
            : User.IsInRole(AppRoles.Lecturer) ? ViewerRole.Lecturer : ViewerRole.Student;
        return ToAction(await sender.Send(new GetTopicScoresQuery(id, CurrentUserId, role), cancellationToken));
    }

    // Nhập hoặc sửa phiếu của một sinh viên theo vai trò chấm của người gọi.
    [HttpPut("{id:guid}/scores")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicScoresDto>>> Save(Guid id, SaveScoreSheetDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new SaveScoreSheetCommand(CurrentUserId, id, dto), cancellationToken));

    [HttpPost("results/confirm")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>> Confirm(TopicIdsDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ConfirmResultsCommand(CurrentUserId, dto.TopicIds), cancellationToken));

    [HttpPost("{id:guid}/results/unconfirm")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<ResultOutcomeDto>>> Unconfirm(Guid id, ReasonDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UnconfirmResultCommand(CurrentUserId, id, dto.Reason), cancellationToken));

    [HttpPost("results/publish")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>> Publish(TopicIdsDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new PublishResultsCommand(CurrentUserId, dto.TopicIds), cancellationToken));

    // Nhắc người có điểm lệch xem lại phiếu (PDR-066 mục 5); không gửi sinh viên.
    [HttpPost("results/remind")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>> Remind(TopicIdsDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RemindDeviationsCommand(CurrentUserId, dto.TopicIds, dto.Message), cancellationToken));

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
