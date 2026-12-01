using Backend.Application.Auth;
using Backend.Application.Common;
using Backend.Application.Evaluations;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Evaluations;

// Phiếu điểm theo từng Sinh viên của một đề tài (P07-S01; PDR-022/023/024/035/050/066).
// Giáo vụ, GVHD, GVPB hiện tại, Chủ tịch/Thư ký xem; người giữ vai trò chấm nhập/sửa phiếu của mình.
[ApiController]
[Route("api/topics/{topicId:guid}/score-sheets")]
[Authorize]
public sealed class ScoreSheetsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<ScoreBoardDto>>> Get(Guid topicId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetScoreBoardQuery(CurrentUserId, CurrentRole, topicId), cancellationToken));

    // role: Supervisor, Reviewer, Chair, Secretary. Body: { version: số phiên bản đang sửa hoặc null khi nhập mới, items }.
    [HttpPut("{studentId:guid}/{role}")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<ScoreBoardDto>>> Save(Guid topicId, Guid studentId, string role, ScoreSheetInputDto input,
        CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new SaveScoreSheetCommand(CurrentUserId, topicId, studentId, role, input), cancellationToken));

    private Guid CurrentUserId => Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value);

    private UserRole CurrentRole =>
        User.IsInRole(AppRoles.AcademicAffairs) ? UserRole.AcademicAffairs
        : User.IsInRole(AppRoles.Lecturer) ? UserRole.Lecturer
        : UserRole.Student;

    private ActionResult ToAction<T>(TopicResult<T> result) => result.Status switch
    {
        TopicResultStatus.Ok => Ok(result.Response),
        TopicResultStatus.NotFound => NotFound(result.Response),
        TopicResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result.Response),
        TopicResultStatus.Invalid => BadRequest(result.Response),
        _ => Conflict(result.Response)
    };
}
