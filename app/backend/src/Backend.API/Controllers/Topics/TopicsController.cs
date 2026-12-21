using Backend.Application.Auth;
using Backend.Application.Common;
using Backend.Application.Topics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Topics;

// Đề tài của đợt (P03-S01, PDR-053): Giáo vụ xem cả đợt, GVHD quản lý đề tài của mình,
// sinh viên xem danh sách đã công bố. Công bố nằm ở POST /api/rounds/{id}/topics/publish.
[ApiController]
[Route("api/topics")]
[Authorize]
public sealed class TopicsController(ISender sender) : ControllerBase
{
    [HttpGet("archive")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-archive")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<Backend.Domain.Interfaces.PublicTopicSummary>>>> Archive(
        [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var term = search?.Trim() ?? string.Empty;
        if (term.Length > 100) return BadRequest(ApiResponse<IReadOnlyList<Backend.Domain.Interfaces.PublicTopicSummary>>.Fail("Từ khóa tối đa 100 ký tự."));
        return Ok(ApiResponse<IReadOnlyList<Backend.Domain.Interfaces.PublicTopicSummary>>.Ok(
            await sender.Send(new SearchCompletedTopicsQuery(term), cancellationToken)));
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundTopicsDto>>> ListRound([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListRoundTopicsQuery(roundId), cancellationToken));

    [HttpGet("mine")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<LecturerTopicsDto>>> ListMine([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListMyTopicsQuery(CurrentUserId, roundId), cancellationToken));

    // "Đề tài đang hướng dẫn" (PDR-079, P8): đề tài mình hướng dẫn ở mọi đợt, lọc chương trình/đợt.
    [HttpGet("supervised")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<SupervisedTopicsDto>>> Supervised([FromQuery] string? program, [FromQuery] Guid? roundId,
        CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListSupervisedTopicsQuery(CurrentUserId, program, roundId), cancellationToken));

    // Side panel: tiến độ, yêu cầu chỉnh sửa đang mở, 5 sự kiện mới nhất. Đề tài của GV khác trả 404.
    [HttpGet("{id:guid}/supervision")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<SupervisionDetailDto>>> Supervision(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetSupervisionQuery(CurrentUserId, id), cancellationToken));

    // Đánh dấu đã xem (huy hiệu Mới), gọi khi GVHD mở side panel hoặc không gian đề tài; lặp không lỗi.
    [HttpPost("{id:guid}/seen")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<bool>>> Seen(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new MarkTopicSeenCommand(CurrentUserId, id), cancellationToken));

    // Giữ chỗ (PDR-068, P9b): lời mời của chính sinh viên, xác nhận/từ chối trong thời gian đăng ký.
    [HttpGet("reservations/mine")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<List<MyReservationDto>>>> MyReservations([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListMyReservationsQuery(CurrentUserId, roundId), cancellationToken));

    [HttpPost("reservations/{id:guid}/confirm")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<List<MyReservationDto>>>> ConfirmReservation(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ConfirmReservationCommand(CurrentUserId, id), cancellationToken));

    [HttpPost("reservations/{id:guid}/decline")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<List<MyReservationDto>>>> DeclineReservation(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new DeclineReservationCommand(CurrentUserId, id), cancellationToken));

    [HttpGet("published")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<RoundTopicsDto>>> ListPublished([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListPublishedTopicsQuery(CurrentUserId, roundId), cancellationToken));

    // Tình trạng nhóm và ghi danh của sinh viên trong đợt (PDR-054).
    [HttpGet("my-registration")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<MyRegistrationDto>>> MyRegistration([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetMyRegistrationQuery(CurrentUserId, roundId), cancellationToken));

    [HttpGet("my-proposals")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<StudentProposalsDto>>> MyProposals([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListMyProposalsQuery(CurrentUserId, roundId), cancellationToken));

    [HttpGet("proposal-supervisors")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TopicPersonDto>>>> ProposalSupervisors([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListProposalSupervisorsQuery(CurrentUserId, roundId), cancellationToken));

    [HttpGet("proposals")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<LecturerProposalsDto>>> Proposals([FromQuery] Guid roundId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ListLecturerProposalsQuery(CurrentUserId, roundId), cancellationToken));

    [HttpPost("proposals")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> CreateProposal(ProposalInputDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new CreateProposalCommand(CurrentUserId, dto), cancellationToken));

    [HttpPut("proposals/{id:guid}")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> UpdateProposal(Guid id, ProposalUpdateDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UpdateProposalCommand(CurrentUserId, id, dto), cancellationToken));

    [HttpDelete("proposals/{id:guid}")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> CancelProposal(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new CancelProposalCommand(CurrentUserId, id), cancellationToken));

    [HttpPost("proposals/{id:guid}/accept")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> AcceptProposal(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new AcceptProposalCommand(CurrentUserId, id), cancellationToken));

    [HttpPost("proposals/{id:guid}/reject")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> RejectProposal(Guid id, RejectProposalDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RejectProposalCommand(CurrentUserId, id, dto.Reason), cancellationToken));

    // Người gọi là đại diện; memberCodes là mã sinh viên thành viên thứ hai (nếu có).
    [HttpPost("{id:guid}/registration")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<MyRegistrationDto>>> Register(Guid id, RegisterTopicDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RegisterTopicCommand(CurrentUserId, id, dto.MemberCodes), cancellationToken));

    // Chỉ đại diện hủy cho cả nhóm; nhóm giữ nguyên (PDR-047, sửa 2026-12-12).
    [HttpDelete("{id:guid}/registration")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<MyRegistrationDto>>> CancelRegistration(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new CancelRegistrationCommand(CurrentUserId, id), cancellationToken));

    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.AcademicAffairs},{AppRoles.Lecturer},{AppRoles.Student}")]
    public async Task<ActionResult<ApiResponse<TopicDetailDto>>> Get(Guid id, CancellationToken cancellationToken)
    {
        var role = User.IsInRole(AppRoles.AcademicAffairs) ? ViewerRole.AcademicAffairs
            : User.IsInRole(AppRoles.Lecturer) ? ViewerRole.Lecturer : ViewerRole.Student;
        return ToAction(await sender.Send(new GetTopicQuery(id, CurrentUserId, role), cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> Create(TopicInputDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new CreateTopicCommand(CurrentUserId, dto), cancellationToken));

    // PDR-092: nhập đề tài từ Excel. preview chỉ kiểm tra; import gửi các dòng hợp lệ, dòng lỗi bỏ qua.
    [HttpPost("import/preview")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicImportResultDto>>> PreviewImport(TopicImportDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ImportTopicsCommand(CurrentUserId, dto, DryRun: true), cancellationToken));

    [HttpPost("import")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicImportResultDto>>> Import(TopicImportDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ImportTopicsCommand(CurrentUserId, dto, DryRun: false), cancellationToken));

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<TopicDto>>> Update(Guid id, TopicInputDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UpdateTopicCommand(CurrentUserId, id, dto), cancellationToken));

    // Trả 200 kèm ApiResponse<bool> vì frontend luôn đọc thân JSON.
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new DeleteTopicCommand(CurrentUserId, id), cancellationToken));

    private Guid CurrentUserId => Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value);

    private ActionResult<ApiResponse<T>> ToAction<T>(TopicResult<T> result) => result.Status switch
    {
        TopicResultStatus.Ok => Ok(result.Response),
        TopicResultStatus.Created => StatusCode(StatusCodes.Status201Created, result.Response),
        TopicResultStatus.NotFound => NotFound(result.Response),
        TopicResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result.Response),
        TopicResultStatus.Invalid => BadRequest(result.Response),
        TopicResultStatus.Unavailable => StatusCode(StatusCodes.Status503ServiceUnavailable, result.Response),
        _ => Conflict(result.Response)
    };
}
