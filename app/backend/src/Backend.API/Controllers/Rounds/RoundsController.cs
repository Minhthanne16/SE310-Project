using Backend.Application.Auth;
using Backend.Application.Common;
using Backend.Application.Rounds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Rounds;

// Đợt khóa luận, mốc thời gian và người tham gia (màn GiaoVu-DotKhoaLuan).
// {kind} là "lecturers" hoặc "students"; giá trị khác trả 400 kèm ApiResponse (validator),
// không dùng ràng buộc route để frontend luôn nhận được thông báo lỗi.
[ApiController]
[Route("api/rounds")]
[Authorize]
public sealed class RoundsController(ISender sender) : ControllerBase
{
    // Xem đợt mở cho cả ba vai trò (Trang chủ GV/SV); thao tác còn lại chỉ Giáo vụ.
    [HttpGet]
    [Authorize(Roles = $"{AppRoles.AcademicAffairs},{AppRoles.Lecturer},{AppRoles.Student}")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RoundDto>>>> GetAll(
        [FromQuery] string? status, [FromQuery] string? program, [FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetRoundsQuery(status, program, search, ViewerId), cancellationToken));

    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.AcademicAffairs},{AppRoles.Lecturer},{AppRoles.Student}")]
    public async Task<ActionResult<ApiResponse<RoundDto>>> GetById(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetRoundQuery(id, ViewerId), cancellationToken));

    // Giáo vụ: null (thấy mọi đợt). GV/SV: mã tài khoản để lọc đợt mình tham gia.
    private Guid? ViewerId => User.IsInRole(AppRoles.AcademicAffairs)
        ? null
        : Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value);

    [HttpPost]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> Create(RoundInputDto dto, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateRoundCommand(dto), cancellationToken);
        return result.Status == RoundResultStatus.Created
            ? CreatedAtAction(nameof(GetById), new { id = result.Response.Data!.Id }, result.Response)
            : ToAction(result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> Update(Guid id, RoundInfoDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UpdateRoundCommand(id, dto, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpGet("defaults/{program}")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<ProgramRoundDefaultsDto>>> GetDefaults(string program, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetProgramDefaultsQuery(program), cancellationToken));

    [HttpPut("{id:guid}/grading")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> UpdateGrading(Guid id, UpdateRoundGradingDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UpdateRoundGradingCommand(id, dto, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpPut("{id:guid}/milestones")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> UpdateMilestones(Guid id, RoundMilestonesInputDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UpdateRoundMilestonesCommand(id, dto, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpPost("{id:guid}/extend-registration")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> ExtendRegistration(Guid id, ExtendRegistrationDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ExtendRegistrationCommand(id, dto, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    // PDR-091: chỉ có khi biến môi trường DEMO_MODE=true; tắt thì trả 404 như không có route.
    [HttpPost("{id:guid}/demo/current-milestone")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> JumpToMilestone(Guid id, JumpToMilestoneDto dto,
        [FromServices] IConfiguration configuration, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("DEMO_MODE"))
            return NotFound(ApiResponse<RoundDto>.Fail("Chế độ demo đang tắt."));
        var result = await sender.Send(new JumpToMilestoneCommand(id, dto.Key, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken);
        if (result.Status == RoundResultStatus.Ok)
        {
            // Chạy ngay các job theo ngày (chốt bản cuối, hết hạn giữ chỗ, đóng đăng ký) thay vì chờ chu kỳ 1–5 phút.
            await sender.Send(new Backend.Application.Submissions.FinalizeExpiredThesesCommand(), cancellationToken);
            await sender.Send(new Backend.Application.Topics.ExpireReservationsCommand(), cancellationToken);
            await sender.Send(new Backend.Application.Topics.CloseRegistrationsCommand(), cancellationToken);
        }
        return ToAction(result);
    }

    [HttpPost("{id:guid}/open")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> Open(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new OpenRoundCommand(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpPost("{id:guid}/finish")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> Finish(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new FinishRoundCommand(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    // Tab Sinh viên ở trang đợt của Giảng viên (PDR-079): HD/PB/HĐ của đợt đều được xem.
    [HttpGet("{id:guid}/students/status")]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<IActionResult> StudentStatus(Guid id, [FromQuery] string? search, [FromQuery] int? limit,
        [FromQuery] int? offset, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRoundStudentBoardQuery(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value),
            search, limit, offset), cancellationToken);
        return result.Status switch
        {
            Backend.Application.Topics.TopicResultStatus.Ok => Ok(result.Response),
            Backend.Application.Topics.TopicResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result.Response),
            _ => NotFound(result.Response)
        };
    }

    // Tab Thành viên ở trang đợt của Sinh viên (PDR-089): chỉ Sinh viên của đợt; không thuộc đợt hoặc đợt Nháp trả 404.
    [HttpGet("{id:guid}/members")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<ApiResponse<RoundMembersDto>>> Members(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetRoundMembersQuery(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    // Xuất hồ sơ đợt (PDR-079): sections = topics,scores,councils,lecturers,files. Không có files → .xlsx,
    // có files → .zip. 409 kèm danh sách đề tài chưa xác nhận khi đòi điểm/PDF mà đợt chưa xác nhận hết.
    [HttpGet("{id:guid}/export")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<IActionResult> Export(Guid id, [FromQuery] string? sections, CancellationToken cancellationToken)
    {
        var parsed = ExportRules.ParseSections(sections);
        if (parsed is null)
            return BadRequest(ApiResponse<object>.Fail(
                "Chọn ít nhất một mục xuất: topics, scores, councils, lecturers, files (không trùng)."));
        var result = await sender.Send(new ExportRoundQuery(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value), parsed), cancellationToken);
        return result.Status switch
        {
            RoundExportStatus.Ok => File(result.Content!, result.ContentType, result.FileName),
            RoundExportStatus.NotFound => NotFound(ApiResponse<object>.Fail(result.Message)),
            RoundExportStatus.Blocked => Conflict(ApiResponse<ExportBlockedDto>.FailWithData(result.Message, result.Blocked!)),
            _ => BadRequest(ApiResponse<object>.Fail(result.Message))
        };
    }

    // Công bố danh sách đề tài cho sinh viên (không hoàn tác); điều kiện xem PublishRoundTopicsHandler.
    [HttpPost("{id:guid}/topics/publish")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> PublishTopics(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new PublishRoundTopicsCommand(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    // Nhắc thủ công (PDR-077): máy chủ tự tính người nhận; mỗi người tối đa một lần mỗi ngày.
    [HttpPost("{id:guid}/reminders/unassigned-students")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<ReminderResultDto>>> RemindUnassignedStudents(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RemindUnassignedStudentsCommand(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpPost("{id:guid}/reminders/lecturers-below-min")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<ReminderResultDto>>> RemindLecturersBelowMin(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RemindLecturersBelowMinCommand(id, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    // Trả 200 kèm ApiResponse<bool> (không phải 204) vì frontend luôn đọc thân JSON.
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new DeleteRoundCommand(id), cancellationToken));

    [HttpGet("people/{kind}")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ParticipantDto>>>> GetPeople(string kind, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPeopleQuery(kind), cancellationToken));

    [HttpGet("{id:guid}/{kind}/candidates")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CandidateDto>>>> GetCandidates(Guid id, string kind, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new GetCandidatesQuery(id, kind), cancellationToken));

    [HttpPost("{id:guid}/{kind}/check")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ParticipantCheckDto>>>> Check(Guid id, string kind, ParticipantCodesDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new CheckParticipantsCommand(id, kind, dto.Codes), cancellationToken));

    [HttpPost("{id:guid}/{kind}")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<AddParticipantsResultDto>>> AddParticipants(Guid id, string kind, ParticipantCodesDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new AddParticipantsCommand(id, kind, dto.Codes, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value), dto.IsSupervisor, dto.IsReviewer, dto.IsCommittee), cancellationToken));

    [HttpDelete("{id:guid}/{kind}/{userId:guid}")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> RemoveParticipant(Guid id, string kind, Guid userId, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new RemoveParticipantCommand(id, kind, userId, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpPut("{id:guid}/lecturers/{userId:guid}/roles")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<RoundDto>>> UpdateLecturerRoles(
        Guid id, Guid userId, UpdateLecturerRolesDto dto, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new UpdateLecturerRolesCommand(
            id, userId, dto.IsSupervisor, dto.IsReviewer, dto.IsCommittee,
            Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    [HttpPost("{id:guid}/lecturers/roles/preview")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<LecturerRolesPreviewResultDto>>> PreviewLecturerRoles(
        Guid id, List<LecturerRoleImportRowDto> rows, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new PreviewLecturerRolesCommand(id, rows), cancellationToken));

    [HttpPost("{id:guid}/lecturers/roles/import")]
    [Authorize(Roles = AppRoles.AcademicAffairs)]
    public async Task<ActionResult<ApiResponse<LecturerRolesImportResultDto>>> ImportLecturerRoles(
        Guid id, List<LecturerRoleImportRowDto> rows, CancellationToken cancellationToken) =>
        ToAction(await sender.Send(new ImportLecturerRolesCommand(
            id, rows, Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken));

    private ActionResult<ApiResponse<T>> ToAction<T>(RoundResult<T> result) => result.Status switch
    {
        RoundResultStatus.Ok => Ok(result.Response),
        RoundResultStatus.Created => StatusCode(StatusCodes.Status201Created, result.Response),
        RoundResultStatus.NotFound => NotFound(result.Response),
        RoundResultStatus.Conflict => Conflict(result.Response),
        _ => BadRequest(result.Response)
    };
}
