using System.Globalization;
using Backend.Domain.Entities;

namespace Backend.Application.Scores;

// Quy tắc chấm điểm và kết quả (P07, PDR-035/049/050/065/066, PDR-005/011). Hàm thuần, không truy cập dữ liệu.
public static class ScoreRules
{
    public const int MaxCommentLength = 2000;
    public const int MaxReasonLength = 800;
    public const int MaxMessageLength = 1000;
    public const int MaxBatchSize = 200;

    public const string NotGroupMemberMessage = "Sinh viên không thuộc nhóm của đề tài.";
    public const string NotSupervisorMessage = "Chỉ giảng viên hướng dẫn của đề tài nhập điểm hướng dẫn.";
    public const string NotCouncilMessage = "Bạn không thuộc hội đồng đã công bố của đề tài.";
    public const string ChairOnlyOnDeviationMessage = "Thư ký nhập điểm hội đồng; Chủ tịch chỉ sửa phiếu hội đồng khi điểm hội đồng bị lệch (PDR-066).";
    public const string NotStartedMessage = "Đề tài chưa vào giai đoạn chấm điểm.";
    public const string ConfirmedMessage = "Kết quả đã xác nhận, không sửa được điểm. Giáo vụ hủy xác nhận trước khi sửa.";
    public const string EndedMessage = "Đề tài đã kết thúc, không chấm điểm được.";
    public const string NoTemplateMessage = "Đợt chưa gán mẫu phiếu cho vai trò chấm này.";
    public const string ReviewerChangedMessage = "Phân công phản biện vừa thay đổi; tải lại.";
    public const string CouncilChangedMessage = "Hội đồng vừa thay đổi; tải lại.";
    public const string TemplateLockedMessage = "Đợt đã có phiếu điểm dùng mẫu này; không đổi hay gỡ mẫu được (PDR-026).";

    // Thứ tự hiển thị trùng SCORE_ROLES ở frontend.
    public static readonly ScoreRole[] Roles = [ScoreRole.Chair, ScoreRole.Secretary, ScoreRole.Supervisor, ScoreRole.Reviewer];

    public static bool Derivable(TopicStatus status) =>
        status is TopicStatus.InProgress or TopicStatus.Grading or TopicStatus.Graded or TopicStatus.Deviation;

    // Lý do không nhập/sửa phiếu theo trạng thái đề tài; null = được.
    public static string? StatusBlocker(TopicStatus effective) => effective switch
    {
        TopicStatus.Confirmed => ConfirmedMessage,
        TopicStatus.Completed or TopicStatus.Ineligible => EndedMessage,
        _ when Derivable(effective) => null,
        _ => NotStartedMessage
    };

    public sealed record Leaf(Guid Id, string Name, decimal Max);

    // Tiêu chí cấp cuối (PDR-035): hạng mục con; tiêu chí không có hạng mục con là cấp cuối.
    public static List<Leaf> Leaves(EvaluationTemplate template) => template.Criteria.OrderBy(c => c.SortOrder)
        .SelectMany(c => c.SubCriteria.Count == 0
            ? new[] { new Leaf(c.Id, c.Name, c.MaxScore) }
            : c.SubCriteria.OrderBy(s => s.SortOrder).Select(s => new Leaf(s.Id, $"{c.Name} · {s.Name}", s.MaxScore)).ToArray())
        .ToList();

    // Kiểm điểm từng tiêu chí cấp cuối và trả điểm phiếu thang 10; lỗi đầu tiên theo tiêu chí nếu thiếu/vượt.
    public static string? Validate(EvaluationTemplate template, IReadOnlyCollection<ScoreItemDto> items, out decimal score)
    {
        score = 0;
        var leaves = Leaves(template);
        if (leaves.Count == 0) return "Mẫu phiếu chưa có tiêu chí chấm.";
        if (items.Select(i => i.CriterionId).Distinct().Count() != items.Count) return "Mỗi tiêu chí chỉ nhập một điểm.";
        var known = leaves.Select(l => l.Id).ToHashSet();
        if (items.Any(i => !known.Contains(i.CriterionId))) return "Có tiêu chí không thuộc mẫu phiếu đang dùng.";
        var sum = 0m;
        foreach (var leaf in leaves)
        {
            var item = items.FirstOrDefault(i => i.CriterionId == leaf.Id);
            if (item?.Score is not { } value) return $"Chưa nhập điểm tiêu chí \"{leaf.Name}\".";
            if (value < 0 || value > leaf.Max) return $"Điểm tiêu chí \"{leaf.Name}\" phải từ 0 đến {Format(leaf.Max)}.";
            if (decimal.Round(value, 2) != value) return $"Điểm tiêu chí \"{leaf.Name}\" tối đa hai chữ số thập phân.";
            sum += value;
        }
        score = Math.Round(ThesisScore.ToScale10(sum, template.MaxScore), 2, MidpointRounding.AwayFromZero);
        return null;
    }

    // Điểm KL chưa làm tròn (PDR-066 so lệch với giá trị này); null khi thiếu điểm.
    public static decimal? Raw(IReadOnlyDictionary<ScoreRole, decimal> scores, RoundGradingConfig cfg)
    {
        if (Roles.Any(r => !scores.ContainsKey(r))) return null;
        var weight = cfg.WeightChair + cfg.WeightSecretary + cfg.WeightSupervisor + cfg.WeightReviewer;
        return (cfg.WeightChair * scores[ScoreRole.Chair] + cfg.WeightSecretary * scores[ScoreRole.Secretary]
            + cfg.WeightSupervisor * scores[ScoreRole.Supervisor] + cfg.WeightReviewer * scores[ScoreRole.Reviewer]) / weight;
    }

    // Điểm KL làm tròn hai chữ số (PDR-008/065); null khi thiếu điểm.
    public static decimal? Final(IReadOnlyDictionary<ScoreRole, decimal> scores, RoundGradingConfig cfg) =>
        Raw(scores, cfg) is { } raw ? Math.Round(raw, 2, MidpointRounding.AwayFromZero) : null;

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
            .Select(x => $"Thiếu {string.Join(", ", x.Missing.Select(ScoreRoles.Label))} của {x.Name}"));

    // Lý do không xác nhận được (PDR-049/066); null = xác nhận được. Tính lại từ phiếu, không tin trạng thái đã lưu.
    public static string? ConfirmBlocker(TopicStatus effective, IReadOnlyCollection<Student> students, IReadOnlyCollection<ScoreSheet> sheets,
        RoundGradingConfig cfg)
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
            TopicStatus.Graded => null,
            TopicStatus.Deviation => "Còn điểm lệch so với điểm khóa luận. Giảng viên sửa phiếu hết lệch mới xác nhận được.",
            TopicStatus.Grading => $"Chưa đủ điểm. {MissingText(students, sheets)}.",
            _ => "Chưa có điểm."
        };
    }

    // Lý do không công bố được (PDR-049/011/059); null = công bố được.
    public static string? PublishBlocker(TopicStatus effective, bool hasThesis, bool finalLocked, bool finalizeClosed)
    {
        if (effective == TopicStatus.Completed) return "Đã công bố.";
        if (effective == TopicStatus.Ineligible) return "Đề tài đã kết thúc Không đủ điều kiện công bố.";
        if (effective != TopicStatus.Confirmed) return "Chưa xác nhận kết quả. Xác nhận trước rồi mới công bố.";
        if (!hasThesis) return "Nhóm chưa nộp bản khóa luận; chờ Giáo vụ xử lý ngoại lệ (PDR-011).";
        if (!finalLocked && !finalizeClosed) return "Nhóm chưa chốt bản khóa luận cuối và chưa hết hạn chốt.";
        return null;
    }

    // Dấu phẩy thập phân kiểu Việt, không phụ thuộc dữ liệu văn hóa của máy chủ.
    public static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
}
