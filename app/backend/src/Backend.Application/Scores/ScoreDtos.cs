namespace Backend.Application.Scores;

public class ScoreDeviationDto
{
    // CTHĐ | TKHĐ | CBHD | CBPB
    public string Role { get; set; } = string.Empty;
    // |điểm − Điểm KL chưa làm tròn|, làm tròn hai chữ số để hiển thị.
    public decimal Diff { get; set; }
}

// Hàng điểm của một sinh viên: bốn điểm thành phần, Điểm KL và cờ lệch (PDR-065/066).
public class StudentScoreRowDto
{
    public Guid StudentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // Khóa CTHĐ | TKHĐ | CBHD | CBPB; null khi chưa có phiếu.
    public Dictionary<string, decimal?> Scores { get; set; } = [];
    // Điểm KL đã làm tròn và xếp loại; null khi chưa đủ bốn điểm.
    public decimal? Total { get; set; }
    public string? Grade { get; set; }
    public List<ScoreDeviationDto> Deviations { get; set; } = [];
}

public class GradingWeightsDto
{
    public decimal Chair { get; set; }
    public decimal Secretary { get; set; }
    public decimal Supervisor { get; set; }
    public decimal Reviewer { get; set; }
    public decimal DeviationThreshold { get; set; }
}

// Kết quả của một đề tài (`GET /api/topics/{id}/results`).
public class TopicResultDto
{
    public Guid TopicId { get; set; }
    public string Status { get; set; } = string.Empty;
    public GradingWeightsDto Config { get; set; } = new();
    // Sinh viên chỉ nhận dòng của mình và chỉ khi đã công bố.
    public List<StudentScoreRowDto> Students { get; set; } = [];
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
