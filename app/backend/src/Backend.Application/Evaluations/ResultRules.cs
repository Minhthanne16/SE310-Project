using Backend.Application.Submissions;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;

namespace Backend.Application.Evaluations;

// Điểm khóa luận, trạng thái chấm điểm và điều kiện xác nhận/công bố (PDR-005/011/049/059/065/066). Hàm thuần.
public static class ResultRules
{
    public const string AlreadyConfirmedMessage = "Đã xác nhận rồi.";
    public const string AlreadyPublishedConfirmMessage = "Đã công bố, không xác nhận lại được.";
    public const string AlreadyPublishedMessage = "Đã công bố.";
    public const string RoundNotRunningMessage = "Đợt không đang diễn ra nên không xử lý được kết quả.";
    public const string NoScoreMessage = "Chưa có điểm.";
    public const string NotConfirmedMessage = "Chưa xác nhận kết quả. Xác nhận trước rồi mới công bố.";
    public const string NoThesisMessage = "Nhóm chưa nộp bản khóa luận; chờ Giáo vụ xử lý ngoại lệ.";
    public const string NotFinalisedMessage = "Nhóm chưa chốt bản khóa luận cuối và chưa hết hạn chốt.";
    public const string NoDeviationMessage = "Không có điểm lệch.";
    public const string PublishedNoUnconfirmMessage = "Đã công bố, không hủy xác nhận được.";
    public const string NotConfirmedUnconfirmMessage = "Đề tài chưa ở trạng thái Đã xác nhận.";
    public const string ChangedMessage = "Đề tài hoặc phiếu điểm vừa thay đổi. Tải lại để kiểm tra.";

    public static ScoreSet Scores(IEnumerable<ScoreSheet> sheets, Guid studentId)
    {
        var own = sheets.Where(s => s.StudentId == studentId).ToDictionary(s => s.Role, s => s.Score);
        decimal? Of(ScoreRole role) => own.TryGetValue(role, out var score) ? score : null;
        return new ScoreSet(Of(ScoreRole.Chair), Of(ScoreRole.Secretary), Of(ScoreRole.Supervisor), Of(ScoreRole.Reviewer));
    }

    // Điểm KL làm tròn theo PDR-008, hệ số của đợt; chỉ khi đủ bốn điểm.
    public static decimal? Total(ScoreSet scores, RoundGradingConfig config) =>
        scores is { Chair: { } ct, Secretary: { } tk, Supervisor: { } hd, Reviewer: { } pb }
            ? ThesisScore.Calculate(ct, tk, hd, pb, config)
            : null;

    // Trạng thái chấm điểm khi đề tài đã có phiếu (PDR-049): thiếu bất kỳ phiếu nào của bất kỳ SV là Đang cho điểm.
    public static TopicStatus GradingStatus(IReadOnlyCollection<Guid> students, IReadOnlyCollection<ScoreSheet> sheets, RoundGradingConfig config)
    {
        if (students.Count == 0) return TopicStatus.Grading;
        var sets = students.Select(id => Scores(sheets, id)).ToList();
        if (sets.Any(s => ScoreSheetPolicy.Roles.Any(r => s.Get(r) is null))) return TopicStatus.Grading;
        return sets.Any(s => ScoreRules.Deviations(s, config).Count > 0) ? TopicStatus.Deviation : TopicStatus.Graded;
    }

    public static bool IsScoring(TopicStatus effective) =>
        effective is TopicStatus.InProgress or TopicStatus.Grading or TopicStatus.Graded or TopicStatus.Deviation;

    // Đề tài còn ở giai đoạn chấm và đã có phiếu thì suy lại trạng thái từ phiếu, không tin giá trị đã lưu.
    public static TopicStatus Derived(ThesisTopic topic, ThesisRound round, TopicScores scores, DateOnly today)
    {
        var effective = TopicRules.Effective(topic, round, today);
        return IsScoring(effective) && scores.Sheets.Count > 0
            ? GradingStatus(scores.Students.Select(s => s.Id).ToList(), scores.Sheets.ToList(), round.GradingConfig)
            : effective;
    }

    public static string? ConfirmBlocker(ThesisTopic topic, ThesisRound round, TopicScores scores, DateOnly today)
    {
        var effective = TopicRules.Effective(topic, round, today);
        if (effective == TopicStatus.Confirmed) return AlreadyConfirmedMessage;
        if (effective == TopicStatus.Completed) return AlreadyPublishedConfirmMessage;
        if (!IsScoring(effective)) return $"Đề tài đang ở trạng thái {TopicRules.Label(effective)}, chưa có kết quả để xác nhận.";
        if (round.Status != RoundStatus.Running) return RoundNotRunningMessage;
        if (scores.Sheets.Count == 0) return NoScoreMessage;
        return Derived(topic, round, scores, today) switch
        {
            TopicStatus.Graded => null,
            TopicStatus.Deviation =>
                $"Còn điểm lệch từ {ScoreRules.Format(round.GradingConfig.DeviationThreshold)} điểm so với Điểm KL. Giảng viên sửa phiếu hết lệch mới xác nhận được.",
            _ => $"Chưa đủ điểm. {Missing(scores)}."
        };
    }

    // Hết hạn chốt tính cả hạn nộp trễ và hạn bổ sung riêng của nhóm (PDR-041/011/059).
    public static bool FinalDeadlinePassed(ThesisTopic topic, ThesisRound round, DateOnly today) =>
        SubmissionRules.Window(topic, round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.Finalize), SubmissionKind.Thesis, today)
            == SubmissionWindow.Closed;

    public static string? PublishBlocker(ThesisTopic topic, ThesisRound round, TopicScores scores, DateOnly today)
    {
        var effective = TopicRules.Effective(topic, round, today);
        if (effective == TopicStatus.Completed) return AlreadyPublishedMessage;
        if (effective != TopicStatus.Confirmed)
            return ConfirmBlocker(topic, round, scores, today) is { } why ? $"Chưa xác nhận kết quả. {why}" : NotConfirmedMessage;
        if (round.Status != RoundStatus.Running) return RoundNotRunningMessage;
        if (!scores.HasThesis) return NoThesisMessage;
        return topic.FinalThesisSubmissionId is not null || FinalDeadlinePassed(topic, round, today) ? null : NotFinalisedMessage;
    }

    public static string? RemindBlocker(ThesisTopic topic, ThesisRound round, TopicScores scores, DateOnly today) =>
        round.Status == RoundStatus.Running && Derived(topic, round, scores, today) == TopicStatus.Deviation ? null : NoDeviationMessage;

    // Người nhận nhắc lệch điểm (PDR-066): người chấm có điểm lệch; điểm hội đồng lệch thì cả Chủ tịch và Thư ký (OQ-039).
    // Không bao giờ gồm Sinh viên.
    public static List<Guid> ReminderRecipients(ThesisTopic topic, ThesisRound round, TopicScores scores)
    {
        var roles = scores.Students.SelectMany(s => ScoreRules.Deviations(Scores(scores.Sheets, s.Id), round.GradingConfig)).ToHashSet();
        var recipients = new List<Guid?>();
        Guid? SheetGrader(ScoreRole role) => scores.Sheets.FirstOrDefault(s => s.Role == role)?.GraderId;
        if (roles.Contains(ScoreRole.Supervisor)) recipients.Add(topic.SupervisorId);
        if (roles.Contains(ScoreRole.Reviewer)) recipients.Add(topic.ReviewerId ?? SheetGrader(ScoreRole.Reviewer));
        if (roles.Contains(ScoreRole.Chair) || roles.Contains(ScoreRole.Secretary))
        {
            recipients.Add(scores.Council?.ChairId ?? SheetGrader(ScoreRole.Chair));
            recipients.Add(scores.Council?.SecretaryId ?? SheetGrader(ScoreRole.Secretary));
        }
        return recipients.OfType<Guid>().Distinct().ToList();
    }

    // "Thiếu CTHĐ, TKHĐ của Nguyễn Văn A; thiếu CBPB của Trần Thị B"
    private static string Missing(TopicScores scores)
    {
        var parts = scores.Students.Select(student =>
        {
            var set = Scores(scores.Sheets, student.Id);
            var roles = new[] { ScoreRole.Chair, ScoreRole.Secretary, ScoreRole.Supervisor, ScoreRole.Reviewer }
                .Where(r => set.Get(r) is null).Select(ScoreRules.Label).ToList();
            return roles.Count == 0 ? null : $"thiếu {string.Join(", ", roles)} của {student.FullName}";
        }).OfType<string>().ToList();
        if (parts.Count == 0) return "Nhóm chưa có sinh viên";
        var text = string.Join("; ", parts);
        return char.ToUpper(text[0]) + text[1..];
    }
}
