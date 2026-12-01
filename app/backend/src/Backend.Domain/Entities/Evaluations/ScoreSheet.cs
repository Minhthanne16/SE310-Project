using Backend.Domain.Common;

namespace Backend.Domain.Entities;

// Vai trò chấm của một phiếu (P07-S01). Chủ tịch và Thư ký có hai phiếu riêng cùng dùng mẫu Hội đồng (PDR-024).
public enum ScoreRole
{
    Supervisor = 1,
    Reviewer = 2,
    Chair = 3,
    Secretary = 4
}

// Phiếu điểm của một Sinh viên theo một vai trò chấm (PDR-024, PDR-035, PDR-050). Mỗi (đề tài, SV, vai trò) có tối đa
// một phiếu; sửa phiếu tăng Version và ghi ScoreSheetLog.
public class ScoreSheet : BaseEntity
{
    public Guid TopicId { get; set; }
    public Guid StudentId { get; set; }
    public ScoreRole Role { get; set; }
    // Người chấm: GVHD, GVPB, Chủ tịch hoặc Thư ký ở thời điểm lưu phiếu.
    public Guid GraderId { get; set; }
    // Người nhập lần lưu gần nhất (Thư ký nhập cả hai phiếu hội đồng; Chủ tịch có thể sửa khi lệch, PDR-066).
    public Guid EnteredById { get; set; }
    // Hội đồng của lượt bảo vệ có hiệu lực khi chấm (chỉ với phiếu CTHĐ/TKHĐ).
    public Guid? CouncilId { get; set; }
    // Đúng phiên bản mẫu dùng khi chấm (PDR-025/026).
    public Guid TemplateId { get; set; }
    // Tổng điểm các hạng mục cấp cuối theo thang của mẫu; Score là điểm quy về thang 10.
    public decimal Total { get; set; }
    public decimal MaxScore { get; set; }
    public decimal Score { get; set; }
    public int Version { get; set; } = 1;
    public List<ScoreSheetItem> Items { get; set; } = [];
}

// Điểm một hạng mục cấp cuối (EvaluationSubCriterion) của phiếu.
public class ScoreSheetItem
{
    public Guid SheetId { get; set; }
    public Guid SubCriterionId { get; set; }
    public decimal Score { get; set; }
}

// Mỗi lần nhập hoặc sửa phiếu ghi một dòng, không xóa (P07-S01 "ghi mọi lần thay đổi điểm").
public class ScoreSheetLog : BaseEntity
{
    public Guid SheetId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public decimal? PreviousScore { get; set; }
    public decimal NewScore { get; set; }
    // Các hạng mục đổi điểm, dạng "Tên: cũ → mới; ...".
    public string? Detail { get; set; }
}

public static class ScoreSheetActions
{
    public const string Created = "Nhập phiếu";
    public const string Updated = "Sửa phiếu";
}
