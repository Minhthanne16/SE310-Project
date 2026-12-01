namespace Backend.Application.Evaluations;

// Hợp đồng `GET/PUT /api/topics/{topicId}/score-sheets` (P07-S01). Vai trò chấm dùng tên enum ScoreRole:
// Supervisor, Reviewer, Chair, Secretary.
public sealed class ScoreBoardDto
{
    public Guid TopicId { get; set; }
    public string TopicCode { get; set; } = string.Empty;
    public string TopicStatus { get; set; } = string.Empty;
    // Lý do toàn bộ phiếu của đề tài không sửa được (đã xác nhận, chưa vào giai đoạn chấm...); null = còn nhập được.
    public string? LockedReason { get; set; }
    public ScoreCouncilDto? Council { get; set; }
    // Hệ số và ngưỡng lệch của đợt (PDR-065) để giao diện cảnh báo lệch trước khi lưu (PDR-066).
    public Scores.GradingWeightsDto Grading { get; set; } = new();
    public List<ScoreStudentDto> Students { get; set; } = [];
    public List<ScoreTemplateDto> Templates { get; set; } = [];
    // Một dòng cho mỗi (Sinh viên, vai trò chấm), theo thứ tự Sinh viên rồi CBHD, CBPB, CTHĐ, TKHĐ.
    public List<ScoreEntryDto> Entries { get; set; } = [];
}

public sealed class ScorePersonDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class ScoreCouncilDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ScorePersonDto Chair { get; set; } = new();
    public ScorePersonDto Secretary { get; set; } = new();
}

public sealed class ScoreStudentDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // Vai trò có điểm lệch theo PDR-066 khi đã đủ bốn điểm; rỗng khi chưa đủ hoặc không lệch.
    public List<string> DeviatedRoles { get; set; } = [];
}

public sealed class ScoreTemplateDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MaxScore { get; set; }
    public List<ScoreCriterionDto> Criteria { get; set; } = [];
}

public sealed class ScoreCriterionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal MaxScore { get; set; }
    // Hạng mục cấp cuối, nơi nhập điểm.
    public List<ScoreItemDefinitionDto> Items { get; set; } = [];
}

public sealed class ScoreItemDefinitionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MaxScore { get; set; }
}

public sealed class ScoreEntryDto
{
    public Guid StudentId { get; set; }
    public string Role { get; set; } = string.Empty;
    // Người chấm theo phân công hiện tại; null khi chưa có (chưa phân công GVPB, chưa có hội đồng).
    public ScorePersonDto? Grader { get; set; }
    // Mẫu dùng để nhập: mẫu của phiếu đã lưu, hoặc mẫu đang gán cho đợt; null = đợt chưa gán mẫu.
    public Guid? TemplateId { get; set; }
    public bool CanSave { get; set; }
    // Vì sao người xem (là người giữ vai trò này) chưa nhập/sửa được; null với người không giữ vai trò.
    public string? Blocker { get; set; }
    public ScoreSheetDto? Sheet { get; set; }
}

public sealed class ScoreSheetDto
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public Guid TemplateId { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public decimal MaxScore { get; set; }
    // Điểm thang 10.
    public decimal Score { get; set; }
    public ScorePersonDto Grader { get; set; } = new();
    public ScorePersonDto EnteredBy { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<ScoreItemValueDto> Items { get; set; } = [];
    // Mới nhất trước.
    public List<ScoreLogDto> History { get; set; } = [];
}

public sealed class ScoreItemValueDto
{
    public Guid ItemId { get; set; }
    public decimal Score { get; set; }
}

public sealed class ScoreLogDto
{
    public DateTime At { get; set; }
    public ScorePersonDto Actor { get; set; } = new();
    public string Action { get; set; } = string.Empty;
    public decimal? PreviousScore { get; set; }
    public decimal NewScore { get; set; }
    public string? Detail { get; set; }
}

public sealed class ScoreSheetInputDto
{
    // Phiên bản phiếu đang sửa; null khi nhập phiếu mới.
    public int? Version { get; set; }
    public List<ScoreItemInputDto> Items { get; set; } = [];
}

public sealed class ScoreItemInputDto
{
    public Guid ItemId { get; set; }
    public decimal? Score { get; set; }
}
