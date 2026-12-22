using Backend.Application.Evaluations;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;

namespace Backend.Application.Scores;

// P07-S02: hệ quả của một lần lưu phiếu, tính trên phiếu đọc trong khóa dòng đề tài (PDR-049/066).
public static class ScoreFollowUps
{
    private const decimal LowReviewerScore = 5;

    public static ScoreFollowUp Build(ScoreContext ctx, Guid actorId, Guid studentId, ScoreRole role, decimal score,
        TopicStatus current, IReadOnlyList<ScoreSheet> saved, DateTime now)
    {
        var cfg = ctx.Round.GradingConfig;
        var existing = saved.FirstOrDefault(s => s.StudentId == studentId && s.Role == role);
        var after = saved.Where(s => s != existing)
            .Append(new ScoreSheet { TopicId = ctx.Topic.Id, StudentId = studentId, Role = role, Score = score }).ToList();
        var deviations = ResultRules.Deviations(ResultRules.ScoresOf(after, studentId), cfg);
        var label = ScoreRules.Label(role);

        // PDR-066: chặn khi chính điểm đang lưu bị lệch; điểm người khác lệch thì vẫn lưu, gắn cờ và báo người đó.
        if (deviations.FirstOrDefault(d => d.Role == role) is { } own)
        {
            var raw = ResultRules.Raw(ResultRules.ScoresOf(after, studentId), cfg)!.Value;
            return new ScoreFollowUp(
                $"Điểm {label} {ResultRules.Format(Math.Round(score, 2, MidpointRounding.AwayFromZero))} lệch {ResultRules.Format(own.Diff)} " +
                $"so với điểm khóa luận {ResultRules.Format(Math.Round(raw, 2, MidpointRounding.AwayFromZero))} " +
                $"(ngưỡng {ResultRules.Format(cfg.DeviationThreshold)}). Sửa điểm trước khi lưu.", null, [], []);
        }

        var status = ResultRules.Derive(current, ctx.Students.Select(s => s.Id).ToList(), after, cfg);
        var student = ctx.Students.First(s => s.Id == studentId);
        var detail = existing is null
            ? $"SV {student.UserCode} · {label} {ResultRules.Format(Math.Round(score, 2, MidpointRounding.AwayFromZero))}"
            : $"SV {student.UserCode} · {label} {ResultRules.Format(Math.Round(existing.Score, 2, MidpointRounding.AwayFromZero))} → " +
              ResultRules.Format(Math.Round(score, 2, MidpointRounding.AwayFromZero));
        var history = new List<TopicHistoryEntry>();
        if (status != current)
        {
            var started = current is TopicStatus.Registered or TopicStatus.InProgress;
            history.Add(TopicMapping.History(ctx.Topic, actorId, TopicHistoryCategories.Status,
                started ? "Bắt đầu cho điểm" : "Đổi trạng thái chấm điểm", now, $"{TopicRules.Label(current)} → {TopicRules.Label(status)}"));
        }
        history.Add(TopicMapping.History(ctx.Topic, actorId, TopicHistoryCategories.Score, existing is null ? $"Nhập điểm {label}" : $"Sửa điểm {label}",
            now, detail));

        var wasDeviated = ResultRules.Deviations(ResultRules.ScoresOf(saved, studentId), cfg).Select(d => d.Role).ToHashSet();
        var fresh = deviations.Where(d => !wasDeviated.Contains(d.Role)).ToList();
        var batch = Guid.NewGuid();
        var notices = fresh
            .SelectMany(d => Recipients(ctx, d.Role).Select(user => (User: user, d.Role)))
            .Where(x => x.User != actorId)
            .GroupBy(x => x.User)
            .Select(g => ScoreMapping.Notice(batch, g.Key, null,
                $"Điểm {string.Join(", ", g.Select(x => ScoreRules.Label(x.Role)))} của {student.FullName} ({ctx.Topic.Code}) lệch so với điểm khóa luận; xem lại phiếu.",
                ctx.Topic.Id, now))
            .ToList();
        // QĐ 159 Đ13: điểm CBPB dưới 5 chỉ báo Giáo vụ, không chặn luồng (PDR-087). Chỉ báo khi vừa xuống dưới 5.
        if (role == ScoreRole.Reviewer && score < LowReviewerScore && (existing is null || existing.Score >= LowReviewerScore))
            notices.AddRange(ctx.StaffIds.Where(id => id != actorId).Select(id => ScoreMapping.Notice(batch, id, null,
                $"Điểm CBPB của {student.FullName} ({ctx.Topic.Code}) là {ResultRules.Format(score)}, dưới {LowReviewerScore}: chưa đủ điều kiện bảo vệ, cần xử lý theo quy định.",
                ctx.Topic.Id, now)));
        if (fresh.Count > 0)
            history.Add(TopicMapping.History(ctx.Topic, null, TopicHistoryCategories.Score, "Gắn cờ lệch điểm", now,
                $"SV {student.UserCode} · " + string.Join(", ", deviations.Select(d => $"{ScoreRules.Label(d.Role)} lệch {ResultRules.Format(d.Diff)}"))));
        return new ScoreFollowUp(null, status, history, notices);
    }

    // Lệch hội đồng gửi cả Chủ tịch và Thư ký (PDR-066 mục 4).
    private static IEnumerable<Guid> Recipients(ScoreContext ctx, ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => [ctx.Topic.SupervisorId],
        ScoreRole.Reviewer => ctx.Topic.ReviewerId is { } r ? [r] : [],
        _ => ctx.Council is { } c ? [c.ChairId, c.SecretaryId] : []
    };
}
