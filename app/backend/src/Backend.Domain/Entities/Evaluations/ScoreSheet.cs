using Backend.Domain.Common;

namespace Backend.Domain.Entities;

// Bốn thành phần điểm của mỗi sinh viên (BUSINESS_RULES · Chấm điểm). Chủ tịch và Thư ký là hai phiếu riêng
// cùng dùng mẫu Hội đồng (PDR-024).
public enum ScoreRole
{
    Supervisor = 1,
    Reviewer = 2,
    Chair = 3,
    Secretary = 4
}

// Phiếu điểm của một vai trò cho một sinh viên (P07-S01). Một dòng cho mỗi (đề tài, sinh viên, vai trò); sửa phiếu
// ghi đè điểm và lưu giá trị cũ vào lịch sử đề tài. Score là tổng điểm tiêu chí cấp cuối quy về thang 10 (PDR-035).
public class ScoreSheet : BaseEntity
{
    public Guid TopicId { get; set; }
    public Guid StudentId { get; set; }
    public ScoreRole Role { get; set; }
    // Phiên bản mẫu dùng khi chấm (PDR-024/025/026).
    public Guid TemplateId { get; set; }
    // Người mang vai trò chấm (GVHD, GVPB, Chủ tịch, Thư ký) và người bấm lưu (Thư ký nhập hộ Chủ tịch, PDR-050).
    public Guid GraderId { get; set; }
    public Guid EnteredById { get; set; }
    public decimal Score { get; set; }
    // JSON [{ "criterionId": "...", "score": 1.5 }] cho từng tiêu chí cấp cuối.
    public string ItemsJson { get; set; } = "[]";
    public string? Comment { get; set; }
}

public static class ScoreRoles
{
    // Nhãn trùng SCORE_ROLES ở frontend (types/topic.ts).
    public static string Label(ScoreRole role) => role switch
    {
        ScoreRole.Chair => "CTHĐ",
        ScoreRole.Secretary => "TKHĐ",
        ScoreRole.Supervisor => "CBHD",
        _ => "CBPB"
    };

    public static bool TryParse(string? value, out ScoreRole role)
    {
        foreach (var candidate in Enum.GetValues<ScoreRole>())
            if (Label(candidate) == value) { role = candidate; return true; }
        role = default;
        return false;
    }

    public static GradingRole TemplateRole(ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => GradingRole.Supervisor,
        ScoreRole.Reviewer => GradingRole.Reviewer,
        _ => GradingRole.Committee
    };

    public static bool IsCouncil(ScoreRole role) => role is ScoreRole.Chair or ScoreRole.Secretary;
}
