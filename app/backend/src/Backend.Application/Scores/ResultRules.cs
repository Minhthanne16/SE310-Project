using System.Globalization;
using Backend.Application.Evaluations;
using Backend.Domain.Entities;

namespace Backend.Application.Scores;

// Tổng hợp điểm và vòng đời kết quả (P07-S02/S03; PDR-049/065/066/008, PDR-005/011/059). Hàm thuần.
// Phiếu từng vai trò thuộc P07-S01 (Evaluations.ScoreRules, ScoreSheetPolicy).
public static class ResultRules
{
    public const int MaxReasonLength = 800;
    public const int MaxMessageLength = 1000;
    public const int MaxBatchSize = 200;

    // Thứ tự hiển thị trùng SCORE_ROLES ở frontend.
    public static readonly ScoreRole[] Roles = [ScoreRole.Chair, ScoreRole.Secretary, ScoreRole.Supervisor, ScoreRole.Reviewer];

    public static bool IsCouncil(ScoreRole role) => role is ScoreRole.Chair or ScoreRole.Secretary;

    public static bool Derivable(TopicStatus status) =>
        status is TopicStatus.Registered or TopicStatus.InProgress or TopicStatus.Grading or TopicStatus.Graded or TopicStatus.Deviation;

    // Điểm KL chưa làm tròn (PDR-066 so lệch với giá trị này); null khi thiếu điểm.
    public static decimal? Raw(IReadOnlyDictionary<ScoreRole, decimal> scores, RoundGradingConfig cfg) =>
        Roles.Any(r => !scores.ContainsKey(r)) ? null
            : ThesisScore.WeightedAverage(scores[ScoreRole.Chair], scores[ScoreRole.Secretary], scores[ScoreRole.Supervisor],
                scores[ScoreRole.Reviewer], cfg);

    // Điểm KL làm tròn một chữ số thập phân (QĐ 159 Đ13, PDR-087); null khi thiếu điểm.
    public static decimal? Final(IReadOnlyDictionary<ScoreRole, decimal> scores, RoundGradingConfig cfg) =>
        Raw(scores, cfg) is { } raw ? Math.Round(raw, 1, MidpointRounding.AwayFromZero) : null;

    public sealed record Deviation(ScoreRole Role, decimal Diff);

    // PDR-066: điểm lệch khi |điểm − Điểm KL chưa làm tròn| ≥ ngưỡng; chỉ xét khi đủ bốn điểm.
    public static List<Deviation> Deviations(IReadOnlyDictionary<ScoreRole, decimal> scores, RoundGradingConfig cfg) =>
        Raw(scores, cfg) is not { } raw ? []
            : Roles.Select(r => new Deviation(r, Math.Abs(scores[r] - raw)))
                .Where(d => d.Diff >= cfg.DeviationThreshold)
                .Select(d => d with { Diff = Math.Round(d.Diff, 2, MidpointRounding.AwayFromZero) }).ToList();

    public static Dictionary<ScoreRole, decimal> ScoresOf(IEnumerable<ScoreSheet> sheets, Guid studentId) =>
        sheets.Where(s => s.StudentId == studentId).ToDictionary(s => s.Role, s => s.Score);

    // PDR-049: chưa có phiếu giữ trạng thái; có phiếu mà ai đó thiếu thì Đang cho điểm; đủ thì Đã cho điểm hoặc Có lệch điểm.
    public static TopicStatus Derive(TopicStatus current, IReadOnlyCollection<Guid> students, IReadOnlyCollection<ScoreSheet> sheets,
        RoundGradingConfig cfg)
    {
        if (sheets.Count == 0) return current;
        var all = students.Select(id => ScoresOf(sheets, id)).ToList();
        if (all.Count == 0 || all.Any(s => s.Count < Roles.Length)) return TopicStatus.Grading;
        return all.Any(s => Deviations(s, cfg).Count > 0) ? TopicStatus.Deviation : TopicStatus.Graded;
    }

    public sealed record Student(Guid Id, string Name);

    // "Thiếu CTHĐ, TKHĐ của Nguyễn Văn A; thiếu CBPB của Trần Thị B"
    public static string MissingText(IEnumerable<Student> students, IReadOnlyCollection<ScoreSheet> sheets) =>
        string.Join("; ", students
            .Select(s => (s.Name, Missing: Roles.Where(r => !sheets.Any(x => x.StudentId == s.Id && x.Role == r)).ToList()))
            .Where(x => x.Missing.Count > 0)
            .Select(x => $"Thiếu {string.Join(", ", x.Missing.Select(ScoreRules.Label))} của {x.Name}"));

    // Lý do không xác nhận được (PDR-049/066); null = xác nhận được. Tính lại từ phiếu, không tin trạng thái đã lưu.
    public static string? ConfirmBlocker(TopicStatus effective, IReadOnlyCollection<Student> students, IReadOnlyCollection<ScoreSheet> sheets,
        RoundGradingConfig cfg, bool finalLocked)
    {
        switch (effective)
        {
            case TopicStatus.Confirmed: return "Đã xác nhận rồi.";
            case TopicStatus.Completed: return "Đã công bố, không xác nhận lại được.";
            case TopicStatus.Ineligible: return "Đề tài đã kết thúc Không đủ điều kiện công bố.";
        }
        if (!Derivable(effective) || students.Count == 0) return "Chưa có điểm.";
        return Derive(effective, students.Select(s => s.Id).ToList(), sheets, cfg) switch
        {
            // PDR-090: cần bản cuối (nhóm chốt hoặc hệ thống tự chốt bản báo cáo cuối kỳ mới nhất khi hết hạn).
            TopicStatus.Graded => finalLocked ? null : FinalNotLockedMessage,
            TopicStatus.Deviation => "Còn điểm lệch so với điểm khóa luận. Giảng viên sửa phiếu hết lệch mới xác nhận được.",
            TopicStatus.Grading => $"Chưa đủ điểm. {MissingText(students, sheets)}.",
            _ => "Chưa có điểm."
        };
    }

    public const string FinalNotLockedMessage =
        "Nhóm chưa chốt bản cuối. Chờ nhóm bấm Chốt bản cuối hoặc hệ thống tự chốt bản báo cáo cuối kỳ mới nhất khi hết hạn nộp.";

    // Lý do không công bố được (PDR-049/011/059); null = công bố được.
    public static string? PublishBlocker(TopicStatus effective, bool hasThesis, bool finalLocked, bool finalizeClosed)
    {
        if (effective == TopicStatus.Completed) return "Đã công bố.";
        if (effective == TopicStatus.Ineligible) return "Đề tài đã kết thúc Không đủ điều kiện công bố.";
        if (effective != TopicStatus.Confirmed) return "Chưa xác nhận kết quả. Xác nhận trước rồi mới công bố.";
        if (!hasThesis) return "Nhóm chưa nộp báo cáo cuối kỳ; chờ Giáo vụ xử lý ngoại lệ (PDR-011).";
        if (!finalLocked && !finalizeClosed) return "Nhóm chưa chốt bản cuối và chưa hết hạn nộp báo cáo cuối kỳ.";
        return null;
    }

    // Dấu chấm thập phân (DESIGN/02, 2026-12-06), tối đa hai chữ số, không phụ thuộc văn hóa của máy chủ.
    public static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // Điểm tổng (Điểm KL) luôn đủ một chữ số thập phân: 9.0, 7.1 (PDR-087).
    public static string FormatTotal(decimal value) => value.ToString("0.0", CultureInfo.InvariantCulture);
}
