using System.Globalization;
using Backend.Domain.Entities;

namespace Backend.Application.Evaluations;

// Điểm một hạng mục cấp cuối gửi lên; null = bỏ trống.
public sealed record ScoreInput(Guid ItemId, decimal? Score);

// Kết quả kiểm tra phiếu: Errors rỗng thì phiếu hoàn tất và lưu được.
public sealed record ScoreEvaluation(List<string> Errors, decimal Total, decimal Score, List<ScoreInput> Items);

// Bốn điểm thành phần (thang 10) của một Sinh viên; null = chưa có phiếu.
public sealed record ScoreSet(decimal? Chair, decimal? Secretary, decimal? Supervisor, decimal? Reviewer)
{
    public decimal? Get(ScoreRole role) => role switch
    {
        ScoreRole.Chair => Chair,
        ScoreRole.Secretary => Secretary,
        ScoreRole.Supervisor => Supervisor,
        _ => Reviewer
    };
}

// Quy tắc phiếu điểm (P07-S01): PDR-035 (tổng hạng mục cấp cuối), PDR-024 (hai phiếu hội đồng cùng mẫu),
// PDR-066 (lệch so với Điểm KL có hệ số). Hàm thuần.
public static class ScoreRules
{
    public const string UnknownItemMessage = "Có hạng mục không thuộc mẫu phiếu đang dùng. Tải lại phiếu.";


    public static GradingRole TemplateRole(ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => GradingRole.Supervisor,
        ScoreRole.Reviewer => GradingRole.Reviewer,
        _ => GradingRole.Committee
    };

    public static string Label(ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => "CBHD",
        ScoreRole.Reviewer => "CBPB",
        ScoreRole.Chair => "CTHĐ",
        _ => "TKHĐ"
    };

    // Hạng mục cấp cuối là hạng mục con; tiêu chí cha chỉ để nhóm, không cộng thêm (PDR-035).
    public static ScoreEvaluation Evaluate(EvaluationTemplate template, IReadOnlyList<ScoreInput> inputs)
    {
        var errors = new List<string>();
        var leaves = template.Criteria.OrderBy(c => c.SortOrder)
            .SelectMany(c => c.SubCriteria.OrderBy(s => s.SortOrder).Select(s => (Criterion: c, Item: s))).ToList();
        var byId = leaves.ToDictionary(l => l.Item.Id);
        var given = new Dictionary<Guid, decimal?>();
        var unknown = false;
        foreach (var input in inputs)
        {
            if (!byId.TryGetValue(input.ItemId, out var leaf))
            {
                unknown = true;
                continue;
            }
            if (!given.TryAdd(input.ItemId, input.Score))
            {
                var duplicate = $"Hạng mục \"{leaf.Item.Name}\" bị gửi hai lần.";
                if (!errors.Contains(duplicate)) errors.Add(duplicate);
            }
        }
        if (unknown) errors.Add(UnknownItemMessage);

        var items = new List<ScoreInput>();
        foreach (var (criterion, item) in leaves)
        {
            var score = given.GetValueOrDefault(item.Id);
            if (score is not { } value)
            {
                errors.Add($"Chưa chấm hạng mục \"{item.Name}\" (tiêu chí \"{criterion.Name}\").");
                continue;
            }
            if (value < 0 || value > item.MaxScore)
                errors.Add($"Điểm hạng mục \"{item.Name}\" phải từ 0 đến {Format(item.MaxScore)}.");
            else if (decimal.Round(value, 2) != value)
                errors.Add($"Điểm hạng mục \"{item.Name}\" tối đa hai chữ số thập phân.");
            items.Add(new ScoreInput(item.Id, value));
        }

        var total = items.Sum(i => i.Score ?? 0m);
        var scaled = template.MaxScore > 0 ? ThesisScore.ToScale10(total, template.MaxScore) : 0m;
        return new ScoreEvaluation(errors, total, ToHalfPoint(scaled), items);
    }

    // Điểm thành phần lẻ đến 0,5 (QĐ 159 Đ13, PDR-087): làm tròn nửa lên về bội số của 0,5.
    public static decimal ToHalfPoint(decimal score) => Math.Round(score * 2, 0, MidpointRounding.AwayFromZero) / 2;

    // PDR-066: khi đủ bốn điểm, điểm thành phần lệch nếu |điểm − Điểm KL chưa làm tròn| ≥ ngưỡng của đợt.
    public static List<ScoreRole> Deviations(ScoreSet scores, RoundGradingConfig config)
    {
        if (scores is not { Chair: { } ct, Secretary: { } tk, Supervisor: { } hd, Reviewer: { } pb }) return [];
        var average = ThesisScore.WeightedAverage(ct, tk, hd, pb, config);
        return new[] { ScoreRole.Chair, ScoreRole.Secretary, ScoreRole.Supervisor, ScoreRole.Reviewer }
            .Where(role => Math.Abs(scores.Get(role)!.Value - average) >= config.DeviationThreshold)
            .ToList();
    }

    // Dấu chấm thập phân (DESIGN/02, 2026-12-06).
    public static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
