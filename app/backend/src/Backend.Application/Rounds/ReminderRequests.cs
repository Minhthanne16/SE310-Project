using Backend.Domain.Entities;
using Backend.Application.Submissions;
using Backend.Application.Topics;
using Backend.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Backend.Application.Rounds;

// Nhắc trước hạn tự động và hai nút nhắc thủ công của Giáo vụ (PDR-077).
// Người nhận luôn tính ở máy chủ; ReminderDispatch chặn gửi lặp.
public record SendDueMilestoneRemindersCommand : IRequest<int>;
public record RemindUnassignedStudentsCommand(Guid RoundId, Guid ActorId) : IRequest<RoundResult<ReminderResultDto>>;
public record RemindLecturersBelowMinCommand(Guid RoundId, Guid ActorId) : IRequest<RoundResult<ReminderResultDto>>;

public static class ReminderRules
{
    public const string UnassignedKey = "no-topic";
    public const string BelowMinKey = "below-min";

    public const string NotRunningMessage = "Chỉ nhắc được khi đợt đang diễn ra.";
    public const string SubmissionClosedMessage = "Chỉ nhắc được trong thời gian giảng viên gửi đề tài và trước khi công bố danh sách.";
    public const string NobodyUnassignedMessage = "Không còn sinh viên chưa có đề tài.";
    public const string NobodyBelowMinMessage = "Không có giảng viên nào dưới mức tối thiểu.";
    public const string AlreadyRemindedMessage = "Đã nhắc hôm nay. Mỗi người chỉ được nhắc một lần mỗi ngày.";

    public static readonly int[] AllowedDays = [0, 1, 3, 7];

    // Giá trị chọn sẵn theo canvas: báo cáo cuối kỳ 7 ngày, các mốc khác 3 ngày.
    public static int DefaultDays(MilestoneKey key) => key == MilestoneKey.Final ? 7 : 3;

    public static string MilestoneKeyOf(MilestoneKey key) => $"milestone:{RoundRules.KeyName(key)}";

    // Cửa sổ nhắc: từ N ngày trước hạn đến hết ngày hết hạn, để lần chạy bị lỡ vẫn gửi bù.
    public static bool IsDue(RoundMilestone milestone, DateOnly today) =>
        milestone.RemindDaysBefore > 0 && milestone.EndDate is { } end
        && today <= end && today >= end.AddDays(-milestone.RemindDaysBefore);

    // Giảng viên chỉ nhận khi có vai trò ở mục đó: GVHD, GVPB, hội đồng (canvas; xem OQ-040).
    private static bool HasRole(RoundParticipant participant, MilestoneKey key) => key switch
    {
        MilestoneKey.ReviewSchedule => participant.IsReviewer,
        MilestoneKey.DefenseSchedule => participant.IsCommittee,
        MilestoneKey.Grading => participant.IsSupervisor || participant.IsReviewer || participant.IsCommittee,
        _ => participant.IsSupervisor
    };

    public static IEnumerable<RoundParticipant> MilestoneRecipients(ThesisRound round, RoundMilestone milestone) =>
        round.Participants.Where(p => p.User?.IsActive != false && (p.Kind == ParticipantKind.Student
            ? milestone.NotifyAudience != NotifyAudience.Lecturers
            : milestone.NotifyAudience != NotifyAudience.Students && HasRole(p, milestone.Key)));

    // Chưa có đề tài: không thuộc nhóm đang giữ đề tài. Đề xuất đang chờ duyệt vẫn tính là có;
    // đề xuất bị từ chối hoặc đã hủy thì không.
    public static List<Guid> UnassignedStudents(ThesisRound round)
    {
        var heldGroups = round.Topics
            .Where(t => t.Status is not (TopicStatus.Rejected or TopicStatus.Cancelled) && t.GroupId is not null)
            .Select(t => t.GroupId!.Value).ToHashSet();
        var assigned = round.GroupMembers.Where(m => heldGroups.Contains(m.GroupId)).Select(m => m.StudentId).ToHashSet();
        return round.Participants
            .Where(p => p.Kind == ParticipantKind.Student && p.User?.IsActive != false && !assigned.Contains(p.UserId))
            .Select(p => p.UserId).ToList();
    }

    // Trong mốc "GV gửi đề tài" (tính cả hai đầu) và chưa công bố danh sách.
    public static bool SubmissionOpen(ThesisRound round, DateOnly today) =>
        round.Status == RoundStatus.Running && round.TopicsPublishedAt is null
        && round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.TopicSubmission) is { StartDate: { } start, EndDate: { } end }
        && today >= start && today <= end;

    // Chỉ đếm đề tài giảng viên gửi, không tính đề tài sinh viên đề xuất.
    public static Dictionary<Guid, int> LecturersBelowMin(ThesisRound round) =>
        round.Participants
            .Where(p => p.Kind == ParticipantKind.Lecturer && p.IsSupervisor && p.User?.IsActive != false)
            .Select(p => (p.UserId, Count: round.Topics.Count(t => t.SupervisorId == p.UserId
                && t.Source == TopicSource.Lecturer && t.Status != TopicStatus.Cancelled)))
            .Where(x => x.Count < round.LecturerLoadMin)
            .ToDictionary(x => x.UserId, x => x.Count);

    public static string FinalOverdueKey(Guid groupId) => $"final-overdue:{groupId:N}";

    // Nhóm đã quá hạn nộp báo cáo cuối kỳ hiệu lực (hạn thường, hoặc hạn trễ nếu mốc bật nộp trễ) mà chưa có
    // bản nộp Final nào đã lưu. Trả đề tài và hạn hiệu lực; không có hạn riêng cho báo cáo cuối kỳ (PDR-084 mục 7).
    public static List<(ThesisTopic Topic, DateOnly Deadline)> FinalOverdueTopics(ThesisRound round, DateOnly today,
        IReadOnlySet<Guid> topicsWithFinal)
    {
        var milestone = round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.Final);
        if (SubmissionRules.Window(milestone, today) != SubmissionWindow.Closed) return [];
        var deadline = SubmissionRules.LateDeadline(milestone) ?? milestone!.EndDate!.Value;
        return round.Topics
            .Where(t => t.GroupId is { } group && round.GroupMembers.Any(m => m.GroupId == group)
                && TopicRules.Effective(t, round, today) == TopicStatus.InProgress && !topicsWithFinal.Contains(t.Id))
            .Select(t => (t, deadline)).ToList();
    }

    public static string Href(ParticipantKind kind, Guid roundId) =>
        kind == ParticipantKind.Lecturer ? RoundMapping.LecturerRoundHref(roundId) : RoundMapping.StudentRoundHref(roundId);
}

public sealed class SendDueMilestoneRemindersHandler(IRoundRepository rounds, IReminderRepository reminders, TimeProvider clock,
    ILogger<SendDueMilestoneRemindersHandler> logger) : IRequestHandler<SendDueMilestoneRemindersCommand, int>
{
    public async Task<int> Handle(SendDueMilestoneRemindersCommand request, CancellationToken cancellationToken)
    {
        var today = RoundRules.TodayVietnam(clock);
        var now = clock.GetUtcNow().UtcDateTime;
        var sent = 0;
        foreach (var round in await rounds.ListAsync(RoundStatus.Running, null, null, cancellationToken))
        {
            foreach (var milestone in round.Milestones.Where(m => ReminderRules.IsDue(m, today)))
            {
                // Mỗi (đợt, mốc) độc lập: một lượt lỗi chỉ ghi log, lượt chạy sau gửi bù.
                try
                {
                    sent += await SendMilestone(round, milestone, now, cancellationToken);
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogError(error, "Milestone reminder failed for round {RoundId}, milestone {Milestone}",
                        round.Id, milestone.Key);
                }
            }
            try
            {
                sent += await SendFinalOverdue(round, today, now, cancellationToken);
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(error, "Final report overdue alert failed for round {RoundId}", round.Id);
            }
        }
        return sent;
    }

    // Cảnh báo Giáo vụ (chỉ trong hệ thống, không email), một lần cho mỗi (nhóm, hạn).
    private async Task<int> SendFinalOverdue(ThesisRound round, DateOnly today, DateTime now, CancellationToken cancellationToken)
    {
        var overdue = ReminderRules.FinalOverdueTopics(round, today,
            await reminders.ListTopicIdsWithSubmissionAsync(round.Id, SubmissionKind.Final, cancellationToken));
        if (overdue.Count == 0) return 0;
        var staff = await reminders.ListActiveStaffIdsAsync(cancellationToken);
        var sent = 0;
        foreach (var (topic, deadline) in overdue)
        {
            var key = ReminderRules.FinalOverdueKey(topic.GroupId!.Value);
            var done = (await reminders.ListSentRecipientsAsync(round.Id, key, deadline, cancellationToken)).ToHashSet();
            var recipients = staff.Where(id => !done.Contains(id)).ToList();
            if (recipients.Count == 0) continue;
            var batch = Guid.NewGuid();
            var text = $"[Quá hạn] Nhóm của đề tài {topic.Code} “{topic.Title}” (đợt “{round.Name}”) chưa có báo cáo cuối kỳ; " +
                       $"hạn nộp đã hết ngày {deadline:dd'/'MM'/'yyyy}.";
            sent += (await reminders.TrySendAsync(
                recipients.Select(id => new ReminderDispatch
                {
                    RoundId = round.Id, Key = key, DueDate = deadline, RecipientUserId = id, CreatedAt = now
                }).ToList(),
                recipients.Select(id => new Notification
                {
                    BatchId = batch, RecipientUserId = id, Kind = NotificationKinds.Deadline,
                    Text = text, Href = $"/de-tai/{topic.Id}", CreatedAt = now
                }).ToList(), cancellationToken)).Count;
        }
        return sent;
    }

    private async Task<int> SendMilestone(ThesisRound round, RoundMilestone milestone, DateTime now,
        CancellationToken cancellationToken)
    {
        var key = ReminderRules.MilestoneKeyOf(milestone.Key);
        var end = milestone.EndDate!.Value;
        var done = (await reminders.ListSentRecipientsAsync(round.Id, key, end, cancellationToken)).ToHashSet();
        var recipients = ReminderRules.MilestoneRecipients(round, milestone).Where(p => !done.Contains(p.UserId)).ToList();
        if (recipients.Count == 0) return 0;

        var batch = Guid.NewGuid();
        var text = $"[Nhắc hạn] “{RoundRules.Name(milestone.Key)}” của đợt “{round.Name}” hết hạn lúc 23:59 ngày {end:dd'/'MM'/'yyyy}.";
        var sent = await reminders.TrySendAsync(
            recipients.Select(p => new ReminderDispatch
            {
                RoundId = round.Id, Key = key, DueDate = end, RecipientUserId = p.UserId, CreatedAt = now
            }).ToList(),
            recipients.Select(p => new Notification
            {
                BatchId = batch, RecipientUserId = p.UserId, Kind = NotificationKinds.Deadline,
                Text = text, Href = ReminderRules.Href(p.Kind, round.Id), CreatedAt = now
            }).ToList(), cancellationToken);
        return sent.Count;
    }
}

public sealed class ManualReminderHandlers(IRoundRepository rounds, IReminderRepository reminders, TimeProvider clock) :
    IRequestHandler<RemindUnassignedStudentsCommand, RoundResult<ReminderResultDto>>,
    IRequestHandler<RemindLecturersBelowMinCommand, RoundResult<ReminderResultDto>>
{
    public async Task<RoundResult<ReminderResultDto>> Handle(RemindUnassignedStudentsCommand request, CancellationToken ct)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null) return Fail(RoundResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (round.Status != RoundStatus.Running) return Fail(RoundResultStatus.Conflict, ReminderRules.NotRunningMessage);
        var targets = ReminderRules.UnassignedStudents(round);
        if (targets.Count == 0) return Fail(RoundResultStatus.Conflict, ReminderRules.NobodyUnassignedMessage);

        var today = RoundRules.TodayVietnam(clock);
        var end = round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.TopicRegistration)?.EndDate;
        var next = end is not { } deadline ? string.Empty
            : today <= deadline ? $" Hạn đăng ký đến 23:59 ngày {deadline:dd'/'MM'/'yyyy}."
            : " Đã hết hạn đăng ký, hãy liên hệ Giáo vụ.";
        return await Send(round, ReminderRules.UnassignedKey, targets, ParticipantKind.Student, request.ActorId,
            _ => $"[Nhắc đăng ký] Bạn chưa có đề tài trong đợt “{round.Name}”.{next}", "sinh viên", ct);
    }

    public async Task<RoundResult<ReminderResultDto>> Handle(RemindLecturersBelowMinCommand request, CancellationToken ct)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null) return Fail(RoundResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (round.Status != RoundStatus.Running) return Fail(RoundResultStatus.Conflict, ReminderRules.NotRunningMessage);
        if (!ReminderRules.SubmissionOpen(round, RoundRules.TodayVietnam(clock)))
            return Fail(RoundResultStatus.Conflict, ReminderRules.SubmissionClosedMessage);
        var below = ReminderRules.LecturersBelowMin(round);
        if (below.Count == 0) return Fail(RoundResultStatus.Conflict, ReminderRules.NobodyBelowMinMessage);

        var end = round.Milestones.First(m => m.Key == MilestoneKey.TopicSubmission).EndDate!.Value;
        return await Send(round, ReminderRules.BelowMinKey, below.Keys.ToList(), ParticipantKind.Lecturer, request.ActorId,
            id => $"[Nhắc gửi đề tài] Bạn đã gửi {below[id]}/{round.LecturerLoadMin} đề tài tối thiểu của đợt “{round.Name}”. " +
                  $"Hạn gửi đến 23:59 ngày {end:dd'/'MM'/'yyyy}.", "giảng viên", ct);
    }

    private async Task<RoundResult<ReminderResultDto>> Send(ThesisRound round, string key, IReadOnlyList<Guid> targets,
        ParticipantKind kind, Guid actorId, Func<Guid, string> text, string noun, CancellationToken ct)
    {
        var today = RoundRules.TodayVietnam(clock);
        var now = clock.GetUtcNow().UtcDateTime;
        var done = (await reminders.ListSentRecipientsAsync(round.Id, key, today, ct)).ToHashSet();
        var recipients = targets.Where(id => !done.Contains(id)).ToList();
        if (recipients.Count == 0) return Fail(RoundResultStatus.Conflict, ReminderRules.AlreadyRemindedMessage);

        var batch = Guid.NewGuid();
        var sent = await reminders.TrySendAsync(
            recipients.Select(id => new ReminderDispatch
            {
                RoundId = round.Id, Key = key, DueDate = today, RecipientUserId = id, CreatedAt = now
            }).ToList(),
            recipients.Select(id => new Notification
            {
                BatchId = batch, RecipientUserId = id, SenderUserId = actorId, Kind = NotificationKinds.Deadline,
                Text = text(id), Href = ReminderRules.Href(kind, round.Id), CreatedAt = now
            }).ToList(), ct);
        if (sent.Count == 0) return Fail(RoundResultStatus.Conflict, ReminderRules.AlreadyRemindedMessage);
        return RoundResult<ReminderResultDto>.Ok(
            new ReminderResultDto { Sent = sent.Count, AlreadyRemindedToday = targets.Count - sent.Count },
            $"Đã gửi nhắc cho {sent.Count} {noun}.");
    }

    private static RoundResult<ReminderResultDto> Fail(RoundResultStatus status, string message) =>
        RoundResult<ReminderResultDto>.Fail(status, message);
}
