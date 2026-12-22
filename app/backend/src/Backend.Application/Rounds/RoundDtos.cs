using System.Text.Json.Serialization;

namespace Backend.Application.Rounds;

// Hợp đồng khớp frontend app/frontend/src/types/round.ts. Trạng thái, chương trình,
// đối tượng thông báo đi qua API bằng nhãn tiếng Việt; khóa mốc dạng camelCase.
public sealed class RoundDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public string PeriodLabel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int LecturerLoadMin { get; set; }
    public int LecturerLoadMax { get; set; }
    public int MaxGroupSize { get; set; } = 2;
    public RoundGradingDto Grading { get; set; } = new();
    // Thời điểm công bố danh sách đề tài (ISO 8601, UTC); null nếu chưa công bố.
    public string? TopicsPublishedAt { get; set; }
    public List<RoundMilestoneDto> Milestones { get; set; } = [];
    public List<Guid> LecturerIds { get; set; } = [];
    public List<Guid> StudentIds { get; set; } = [];
    public List<Guid> LockedStudentIds { get; set; } = [];
    public List<Guid> LockedLecturerIds { get; set; } = [];
    public Dictionary<Guid, string> RemovalBlockers { get; set; } = [];
    public List<RoundLecturerRoleDto> LecturerRoles { get; set; } = [];
    public RoundTopicSummaryDto TopicSummary { get; set; } = new();
}

public sealed class RoundMilestoneDto
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // yyyy-MM-dd; chuỗi rỗng nghĩa là chưa đặt ngày.
    public string StartDate { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public string NotifyAudience { get; set; } = string.Empty;
    // Chỉ khác null với Đề cương, Giữa kỳ, Cuối kỳ.
    public bool? AllowLate { get; set; }
    // Hạn nộp trễ riêng của mốc (PDR-041), yyyy-MM-dd; chuỗi rỗng nghĩa là chưa đặt.
    public string LateEndDate { get; set; } = string.Empty;
    // Nhắc trước hạn (PDR-077): 1, 3, 7 ngày; 0 = không nhắc.
    public int RemindDaysBefore { get; set; }
}

// Chưa có bảng đề tài nên mọi số đều 0; khóa là 9 nhãn trạng thái đề tài của frontend.
public sealed class RoundTopicSummaryDto
{
    public int Total { get; set; }
    // Số đề tài chưa ở trạng thái kết thúc (Đã hoàn tất, Không đủ điều kiện công bố, Không có nhóm,
    // Bị từ chối đều không tính; PDR-031). Tính từ đề tài thật theo trạng thái hiển thị (PDR-049, PDR-053).
    public int PendingResultCount { get; set; }
    public List<PendingRoundTopicDto> PendingTopics { get; set; } = [];
    public Dictionary<string, int> ByStatus { get; set; } = [];
}

public sealed record PendingRoundTopicDto(Guid Id, string Title, string Status);

public sealed class RoundInputDto
{
    public string Name { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public string PeriodLabel { get; set; } = string.Empty;
    // Đợt nguồn để sao chép khung cấu hình (PDR-034); null hoặc rỗng = đợt trống.
    public string? CopyFromId { get; set; }
}

public sealed class RoundInfoDto
{
    public string Name { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public string PeriodLabel { get; set; } = string.Empty;
    // null = giữ nguyên mức hiện có.
    public int? LecturerLoadMin { get; set; }
    public int? LecturerLoadMax { get; set; }
    // PDR-069: Số SV tối đa mỗi nhóm (1..10, mặc định 2).
    public int? MaxGroupSize { get; set; }
    // PDR-069: lưu số tối đa (giá trị sau khi cập nhật) làm mặc định của chương trình.
    public bool SaveGroupSizeAsProgramDefault { get; set; }
}

public sealed class RoundGradingDto
{
    public decimal WeightChair { get; set; } = 1;
    public decimal WeightSecretary { get; set; } = 1;
    public decimal WeightSupervisor { get; set; } = 2;
    public decimal WeightReviewer { get; set; } = 2;
    public decimal DeviationThreshold { get; set; } = 2;
    public decimal ExcellentMin { get; set; } = 9;
    public decimal GoodMin { get; set; } = 8;
    public decimal FairMin { get; set; } = 7;
    public decimal AverageMin { get; set; } = 5;
}

public sealed class UpdateRoundGradingDto
{
    public decimal WeightChair { get; set; } = 1;
    public decimal WeightSecretary { get; set; } = 1;
    public decimal WeightSupervisor { get; set; } = 2;
    public decimal WeightReviewer { get; set; } = 2;
    public decimal DeviationThreshold { get; set; } = 2;
    // null = giữ cận đang lưu (caller cũ không gửi).
    public decimal? ExcellentMin { get; set; }
    public decimal? GoodMin { get; set; }
    public decimal? FairMin { get; set; }
    public decimal? AverageMin { get; set; }
    public bool SaveAsProgramDefault { get; set; }
}

public sealed class ProgramRoundDefaultsDto
{
    public string Program { get; set; } = string.Empty;
    public int MaxGroupSize { get; set; } = 2;
    public decimal WeightChair { get; set; } = 1;
    public decimal WeightSecretary { get; set; } = 1;
    public decimal WeightSupervisor { get; set; } = 2;
    public decimal WeightReviewer { get; set; } = 2;
    public decimal DeviationThreshold { get; set; } = 2;
    public decimal ExcellentMin { get; set; } = 9;
    public decimal GoodMin { get; set; } = 8;
    public decimal FairMin { get; set; } = 7;
    public decimal AverageMin { get; set; } = 5;
}

// PDR-085: chỉ dời ngày kết thúc mốc đăng ký đề tài, kèm lý do.
public sealed class ExtendRegistrationDto
{
    // yyyy-MM-dd
    public string NewEndDate { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

// PDR-091: khóa mốc dạng camelCase như RoundMilestoneDto.Key, ví dụ "outline".
public sealed class JumpToMilestoneDto
{
    public string Key { get; set; } = string.Empty;
}

public sealed class RoundMilestonesInputDto
{
    public List<RoundMilestoneInputDto> Milestones { get; set; } = [];
}

public sealed class RoundMilestoneInputDto
{
    public string Key { get; set; } = string.Empty;
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public string NotifyAudience { get; set; } = string.Empty;
    public bool? AllowLate { get; set; }
    // yyyy-MM-dd; null hoặc rỗng = không đặt hạn trễ.
    public string? LateEndDate { get; set; }
    // 0, 1, 3, 7; null = giữ giá trị đang lưu.
    public int? RemindDaysBefore { get; set; }
}

// Kết quả một lần Giáo vụ bấm nhắc (PDR-077).
public sealed class ReminderResultDto
{
    public int Sent { get; set; }
    // Người đã được nhắc cùng loại trong hôm nay nên không gửi lại.
    public int AlreadyRemindedToday { get; set; }
}

public sealed class ParticipantDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // Lớp (sinh viên) hoặc bộ môn (giảng viên).
    public string Unit { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    // Đang hoạt động | Chưa đăng nhập | Vô hiệu hóa
    public string AccountStatus { get; set; } = string.Empty;
}

public sealed class CandidateDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string AccountStatus { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BlockedReason { get; set; }
}

public sealed class ParticipantCheckDto
{
    // Đúng như người dùng nhập (mã hoặc email), đã cắt khoảng trắng.
    public string Code { get; set; } = string.Empty;
    // valid | notFound | alreadyInRound | inOtherRound
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ParticipantDto? Participant { get; set; }
}

public sealed class ParticipantCodesDto
{
    public List<string> Codes { get; set; } = [];
    public bool? IsSupervisor { get; set; }
    public bool? IsReviewer { get; set; }
    public bool? IsCommittee { get; set; }
}

public sealed class AddParticipantsResultDto
{
    public RoundDto Round { get; set; } = new();
    public List<ParticipantCheckDto> Results { get; set; } = [];
    public int Added { get; set; }
}

public sealed class RoundLecturerRoleDto
{
    public Guid UserId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public bool IsSupervisor { get; set; }
    public bool IsReviewer { get; set; }
    public bool IsCommittee { get; set; }
}

public sealed class UpdateLecturerRolesDto
{
    public bool IsSupervisor { get; set; }
    public bool IsReviewer { get; set; }
    public bool IsCommittee { get; set; }
}

public sealed class LecturerRoleImportRowDto
{
    public string Code { get; set; } = string.Empty;
    public bool IsSupervisor { get; set; }
    public bool IsReviewer { get; set; }
    public bool IsCommittee { get; set; }
}

public sealed class LecturerRolesPreviewResultDto
{
    public List<LecturerRolePreviewItemDto> Valid { get; set; } = [];
    public List<LecturerRolePreviewErrorDto> Errors { get; set; } = [];
}

public sealed class LecturerRolePreviewItemDto
{
    public Guid UserId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public bool IsSupervisor { get; set; }
    public bool IsReviewer { get; set; }
    public bool IsCommittee { get; set; }
    public bool IsNew { get; set; }
}

public sealed class LecturerRolePreviewErrorDto
{
    public string Code { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class LecturerRolesImportResultDto
{
    public int UpdatedCount { get; set; }
    public int AddedCount { get; set; }
    public List<RoundLecturerRoleDto> Roles { get; set; } = [];
}
