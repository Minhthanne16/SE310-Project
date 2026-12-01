using Backend.Application.Evaluations;

namespace Backend.Application.Scores;

// Điểm một tiêu chí cấp cuối (CriterionId là id tiêu chí hoặc hạng mục con). Score null = chưa nhập.
public class ScoreItemDto
{
    public Guid CriterionId { get; set; }
    public decimal? Score { get; set; }
}

public class SaveScoreSheetDto
{
    public Guid StudentId { get; set; }
    // CTHĐ | TKHĐ | CBHD | CBPB
    public string? Role { get; set; }
    public List<ScoreItemDto>? Items { get; set; }
    public string? Comment { get; set; }
}

public class ScoreSheetDto
{
    // CTHĐ | TKHĐ | CBHD | CBPB
    public string Role { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public List<ScoreItemDto> Items { get; set; } = [];
    public string? Comment { get; set; }
    public string Grader { get; set; } = string.Empty;
    public string EnteredBy { get; set; } = string.Empty;
    public Guid TemplateId { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
    // Điểm này lệch so với Điểm KL (PDR-066).
    public bool Deviated { get; set; }
}

public class ScoreDeviationDto
{
    public string Role { get; set; } = string.Empty;
    // |điểm − Điểm KL chưa làm tròn|, làm tròn hai chữ số để hiển thị.
    public decimal Diff { get; set; }
}

public class StudentScoresDto
{
    public Guid StudentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<ScoreSheetDto> Sheets { get; set; } = [];
    // Điểm KL đã làm tròn và xếp loại; null khi chưa đủ bốn điểm.
    public decimal? Total { get; set; }
    public string? Grade { get; set; }
    public List<ScoreDeviationDto> Deviations { get; set; } = [];
}

// Phiếu của một vai trò với người xem: mẫu dùng để nhập và lý do không nhập được.
public class ScoreRoleDto
{
    public string Role { get; set; } = string.Empty;
    public string Grader { get; set; } = string.Empty;
    public bool CanEdit { get; set; }
    public string? Blocker { get; set; }
    public Guid? TemplateId { get; set; }
    public string? TemplateName { get; set; }
    public decimal? TemplateMaxScore { get; set; }
    public List<EvaluationCriterionDto> Criteria { get; set; } = [];
}

public class GradingWeightsDto
{
    public decimal Chair { get; set; }
    public decimal Secretary { get; set; }
    public decimal Supervisor { get; set; }
    public decimal Reviewer { get; set; }
    public decimal DeviationThreshold { get; set; }
}

public class TopicScoresDto
{
    public Guid TopicId { get; set; }
    public string Status { get; set; } = string.Empty;
    public GradingWeightsDto Config { get; set; } = new();
    // Sinh viên chỉ nhận dòng của mình và chỉ khi đã công bố.
    public List<StudentScoresDto> Students { get; set; } = [];
    // Rỗng với sinh viên và Giáo vụ.
    public List<ScoreRoleDto> Roles { get; set; } = [];
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    // Chỉ Giáo vụ nhận lý do không xác nhận/công bố được; null = được.
    public string? ConfirmBlocker { get; set; }
    public string? PublishBlocker { get; set; }
}

public class TopicIdsDto
{
    public List<Guid>? TopicIds { get; set; }
    // Nội dung nhắc lệch điểm (không bắt buộc).
    public string? Message { get; set; }
}

public class ReasonDto
{
    public string? Reason { get; set; }
}

// Kết quả từng đề tài của thao tác kết quả (PDR-049): ok=false là bị bỏ qua, giữ nguyên trạng thái.
public class ResultOutcomeDto
{
    public Guid TopicId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool Ok { get; set; }
    public string Message { get; set; } = string.Empty;
}

// Hàng điểm rút gọn trong danh sách đề tài của đợt (Giáo vụ).
public class StudentScoreRowDto
{
    public Guid StudentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // Khóa CTHĐ | TKHĐ | CBHD | CBPB; null khi chưa có phiếu.
    public Dictionary<string, decimal?> Scores { get; set; } = [];
    public decimal? Total { get; set; }
    public List<ScoreDeviationDto> Deviations { get; set; } = [];
}
