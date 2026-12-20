using Backend.Application.Evaluations;
using Backend.Application.Rounds;
using Backend.Application.Submissions;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Backend.Application.Scores;

public record GetTopicResultQuery(Guid TopicId, Guid ViewerId, ViewerRole Role) : IRequest<TopicResult<TopicResultDto>>;
public record ConfirmResultsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds) : IRequest<TopicResult<IReadOnlyList<ResultOutcomeDto>>>;
public record UnconfirmResultCommand(Guid ActorId, Guid TopicId, string? Reason) : IRequest<TopicResult<ResultOutcomeDto>>;
public record PublishResultsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds) : IRequest<TopicResult<IReadOnlyList<ResultOutcomeDto>>>;
public record RemindDeviationsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds, string? Message)
    : IRequest<TopicResult<IReadOnlyList<ResultOutcomeDto>>>;

// Dữ liệu kết quả của một đề tài đọc cùng lúc (trong khóa dòng đề tài khi ghi).
internal sealed record ResultContext(ThesisTopic Topic, ThesisRound Round, TopicStatus Effective, List<ResultRules.Student> Students,
    Dictionary<Guid, string> StudentCodes, IReadOnlyList<ScoreSheet> Sheets, DefenseCouncil? Council)
{
    public RoundGradingConfig Config => Round.GradingConfig;

    public Guid? GraderOf(ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => Topic.SupervisorId,
        ScoreRole.Reviewer => Topic.ReviewerId,
        ScoreRole.Chair => Council?.ChairId,
        _ => Council?.SecretaryId
    };

    // Người nhận thông báo lệch của một vai trò: lệch hội đồng gửi cả Chủ tịch và Thư ký (PDR-066 mục 4).
    public IEnumerable<Guid> RecipientsOf(ScoreRole role) => ResultRules.IsCouncil(role)
        ? new[] { Council?.ChairId, Council?.SecretaryId }.OfType<Guid>()
        : new[] { GraderOf(role) }.OfType<Guid>();
}

public static class ScoreMapping
{
    // Hàng điểm theo thành viên nhóm (đại diện trước) cho danh sách/chi tiết đề tài và màn kết quả.
    public static List<StudentScoreRowDto> Rows(IEnumerable<GroupMemberDto> members, IReadOnlyCollection<ScoreSheet> sheets, RoundGradingConfig cfg) =>
        members.Select(m => Row(m.Id, m.Code, m.Name, sheets, cfg)).ToList();

    public static StudentScoreRowDto Row(Guid id, string code, string name, IReadOnlyCollection<ScoreSheet> sheets, RoundGradingConfig cfg)
    {
        var map = ResultRules.ScoresOf(sheets, id);
        var total = ResultRules.Final(map, cfg);
        return new StudentScoreRowDto
        {
            StudentId = id, Code = code, Name = name,
            Scores = ResultRules.Roles.ToDictionary(ScoreRules.Label, r => map.TryGetValue(r, out var v) ? Math.Round(v, 2, MidpointRounding.AwayFromZero) : (decimal?)null),
            Total = total,
            Grade = total is { } t ? ThesisGrade.Classify(t, cfg) : null,
            Deviations = ResultRules.Deviations(map, cfg).Select(d => new ScoreDeviationDto { Role = ScoreRules.Label(d.Role), Diff = d.Diff }).ToList()
        };
    }

    internal static async Task<ResultContext?> Load(Guid topicId, ITopicRepository topics, IRoundRepository rounds, IGroupRepository groups,
        IScoreRepository scores, DateOnly today, CancellationToken ct)
    {
        var topic = await topics.GetByIdAsync(topicId, ct);
        if (topic is null) return null;
        var round = (await rounds.GetByIdAsync(topic.RoundId, ct))!;
        var members = topic.GroupId is { } groupId && (await groups.GetGroupsAsync([groupId], ct)).GetValueOrDefault(groupId) is { } group
            ? TopicMapping.Members(group.Members, group.RepresentativeId) : [];
        var defense = await topics.GetActiveDefenseAsync(topicId, ct);
        return new ResultContext(topic, round, TopicRules.Effective(topic, round, today),
            members.Select(m => new ResultRules.Student(m.Id, m.Name)).ToList(), members.ToDictionary(m => m.Id, m => m.Code),
            await scores.ListByTopicsAsync([topicId], ct),
            defense?.Council is { Status: CouncilStatus.Published } council ? council : null);
    }

    public static Notification Notice(Guid batchId, Guid recipient, Guid? sender, string text, Guid topicId, DateTime now) => new()
    {
        BatchId = batchId, RecipientUserId = recipient, SenderUserId = sender, Kind = NotificationKinds.Result,
        Text = text, Href = $"/de-tai/{topicId}", CreatedAt = now
    };

    internal static ResultOutcomeDto Outcome(ThesisTopic topic, bool ok, string message) =>
        new() { TopicId = topic.Id, Code = topic.Code, Title = topic.Title, Ok = ok, Message = message };

    internal static string Totals(ResultContext c) => string.Join("; ", c.Students.Select(s =>
        ResultRules.Final(ResultRules.ScoresOf(c.Sheets, s.Id), c.Config) is { } total
            ? $"{c.StudentCodes[s.Id]}: {ResultRules.FormatTotal(total)} ({ThesisGrade.Classify(total, c.Config)})"
            : $"{c.StudentCodes[s.Id]}: chưa đủ điểm"));
}

public sealed class ResultHandler(ITopicRepository topics, IRoundRepository rounds, IGroupRepository groups, IScoreRepository scores,
    ISubmissionRepository submissions, IReminderRepository reminders, TimeProvider clock, ILogger<ResultHandler> logger) :
    IRequestHandler<GetTopicResultQuery, TopicResult<TopicResultDto>>,
    IRequestHandler<ConfirmResultsCommand, TopicResult<IReadOnlyList<ResultOutcomeDto>>>,
    IRequestHandler<UnconfirmResultCommand, TopicResult<ResultOutcomeDto>>,
    IRequestHandler<PublishResultsCommand, TopicResult<IReadOnlyList<ResultOutcomeDto>>>,
    IRequestHandler<RemindDeviationsCommand, TopicResult<IReadOnlyList<ResultOutcomeDto>>>
{
    private DateOnly Today => RoundRules.TodayVietnam(clock);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private Task<ResultContext?> Load(Guid topicId, CancellationToken ct) => ScoreMapping.Load(topicId, topics, rounds, groups, scores, Today, ct);

    // ---------- Xem ----------

    public async Task<TopicResult<TopicResultDto>> Handle(GetTopicResultQuery request, CancellationToken ct)
    {
        var c = await Load(request.TopicId, ct);
        var viewer = request.ViewerId;
        var allowed = c is not null && request.Role switch
        {
            ViewerRole.AcademicAffairs => true,
            ViewerRole.Lecturer => ResultRules.Roles.Any(r => c.GraderOf(r) == viewer),
            _ => c.Students.Any(s => s.Id == viewer)
        };
        if (!allowed) return TopicResult<TopicResultDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);

        // Sinh viên chỉ thấy điểm của mình sau công bố (BUSINESS_RULES, DESIGN · Không gian đề tài).
        var visible = request.Role != ViewerRole.Student ? c!.Students
            : c!.Effective == TopicStatus.Completed ? c.Students.Where(s => s.Id == viewer).ToList() : [];
        var dto = new TopicResultDto
        {
            TopicId = c.Topic.Id,
            Status = TopicRules.Label(c.Effective),
            Config = new GradingWeightsDto
            {
                Chair = c.Config.WeightChair, Secretary = c.Config.WeightSecretary, Supervisor = c.Config.WeightSupervisor,
                Reviewer = c.Config.WeightReviewer, DeviationThreshold = c.Config.DeviationThreshold
            },
            ConfirmedAt = Utc(c.Topic.ResultConfirmedAt),
            PublishedAt = Utc(c.Topic.ResultPublishedAt),
            Students = visible.Select(s => ScoreMapping.Row(s.Id, c.StudentCodes[s.Id], s.Name, c.Sheets, c.Config)).ToList()
        };
        if (request.Role == ViewerRole.AcademicAffairs)
        {
            dto.ConfirmBlocker = ResultRules.ConfirmBlocker(c.Effective, c.Students, c.Sheets, c.Config, c.Topic.FinalThesisSubmissionId is not null);
            dto.PublishBlocker = await PublishBlocker(c, ct);
        }
        return TopicResult<TopicResultDto>.Ok(dto);
    }

    private static DateTime? Utc(DateTime? value) => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;

    private async Task<string?> PublishBlocker(ResultContext c, CancellationToken ct)
    {
        var hasThesis = (await submissions.ListThesesForTopicsAsync([c.Topic.Id], ct)).Count > 0;
        var milestone = c.Round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.Final);
        var closed = milestone?.EndDate is not null &&
            SubmissionRules.Window(c.Topic, milestone, SubmissionKind.Final, Today) == SubmissionWindow.Closed;
        return ResultRules.PublishBlocker(c.Effective, hasThesis, c.Topic.FinalThesisSubmissionId is not null, closed);
    }

    // ---------- Xác nhận, hủy xác nhận, công bố, nhắc lệch (P07-S03) ----------

    private const string UnexpectedErrorMessage = "Không xử lý được đề tài này do lỗi ngoài dự kiến. Thử lại sau.";

    private static string ReminderKey(ThesisTopic topic) => $"deviation:{topic.Code}";

    private static string? BatchError(IReadOnlyList<Guid>? ids) =>
        ids is not { Count: > 0 } ? "Chọn ít nhất một đề tài."
        : ids.Count > ResultRules.MaxBatchSize ? $"Mỗi lần xử lý tối đa {ResultRules.MaxBatchSize} đề tài." : null;

    private async Task<TopicResult<IReadOnlyList<ResultOutcomeDto>>> Batch(IReadOnlyList<Guid>? ids,
        Func<ResultContext, Task<ResultOutcomeDto>> action, CancellationToken ct)
    {
        if (BatchError(ids) is { } error) return TopicResult<IReadOnlyList<ResultOutcomeDto>>.Fail(TopicResultStatus.Invalid, error);
        var outcomes = new List<ResultOutcomeDto>();
        foreach (var id in ids!.Distinct())
        {
            // Mỗi đề tài một transaction đã commit trước đó, nên lỗi ngoài dự kiến chỉ làm hỏng kết quả của đúng đề tài đó.
            try
            {
                outcomes.Add(await One(id, action, ct));
            }
            catch (Exception failure) when (!ct.IsCancellationRequested)
            {
                logger.LogError(failure, "Result processing failed for topic {TopicId}", id);
                outcomes.Add(new ResultOutcomeDto { TopicId = id, Ok = false, Message = UnexpectedErrorMessage });
            }
        }
        var ok = outcomes.Count(o => o.Ok);
        return TopicResult<IReadOnlyList<ResultOutcomeDto>>.Ok(outcomes,
            ok == outcomes.Count ? $"Đã xử lý {ok} đề tài" : $"Đã xử lý {ok}/{outcomes.Count} đề tài; {outcomes.Count - ok} đề tài bị bỏ qua");
    }

    private Task<ResultOutcomeDto> One(Guid topicId, Func<ResultContext, Task<ResultOutcomeDto>> action, CancellationToken ct) =>
        scores.WithTopicLockAsync(topicId, async () =>
        {
            var c = await Load(topicId, ct);
            return c is null ? new ResultOutcomeDto { TopicId = topicId, Ok = false, Message = TopicRules.NotFoundMessage } : await action(c);
        }, ct);

    public Task<TopicResult<IReadOnlyList<ResultOutcomeDto>>> Handle(ConfirmResultsCommand request, CancellationToken ct) =>
        Batch(request.TopicIds, async c =>
        {
            if (ResultRules.ConfirmBlocker(c.Effective, c.Students, c.Sheets, c.Config, c.Topic.FinalThesisSubmissionId is not null) is { } why) return ScoreMapping.Outcome(c.Topic, false, why);
            var now = Now;
            var history = TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, "Xác nhận kết quả", now, ScoreMapping.Totals(c));
            return await scores.TransitionAsync(c.Topic.Id, TopicStatus.Graded, TopicStatus.Confirmed, request.ActorId, now, history, [], ct)
                ? ScoreMapping.Outcome(c.Topic, true, "Đã xác nhận kết quả.")
                : ScoreMapping.Outcome(c.Topic, false, "Trạng thái đề tài vừa thay đổi; tải lại.");
        }, ct);

    public async Task<TopicResult<ResultOutcomeDto>> Handle(UnconfirmResultCommand request, CancellationToken ct)
    {
        var reason = TopicRules.CleanOptional(request.Reason);
        if (reason is null || reason.Length > ResultRules.MaxReasonLength)
            return TopicResult<ResultOutcomeDto>.Fail(TopicResultStatus.Invalid, $"Nhập lý do hủy xác nhận (tối đa {ResultRules.MaxReasonLength} ký tự).");
        var outcome = await One(request.TopicId, async c =>
        {
            // PDR-005: chỉ mở lại trước công bố; sau công bố không có thao tác mở lại thông thường.
            if (c.Effective == TopicStatus.Completed) return ScoreMapping.Outcome(c.Topic, false, "Kết quả đã công bố, không mở lại được (PDR-005).");
            if (c.Effective != TopicStatus.Confirmed) return ScoreMapping.Outcome(c.Topic, false, "Chỉ hủy xác nhận đề tài Đã xác nhận.");
            var now = Now;
            var names = await topics.GetUserNamesAsync(c.Topic.ResultConfirmedById is { } by ? [by] : [], ct);
            // Lần xác nhận cũ vẫn còn ở mục lịch sử "Xác nhận kết quả"; ghi thêm người đã xác nhận để đối chiếu.
            var previous = c.Topic.ResultConfirmedById is { } confirmer
                ? $" · Mở lại lần xác nhận của {names.GetValueOrDefault(confirmer, "Tài khoản đã xóa")}" : string.Empty;
            var history = TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, "Hủy xác nhận kết quả", now,
                $"Lý do: {reason}{previous} · {ScoreMapping.Totals(c)}");
            return await scores.TransitionAsync(c.Topic.Id, TopicStatus.Confirmed, TopicStatus.Graded, request.ActorId, now, history, [], ct)
                ? ScoreMapping.Outcome(c.Topic, true, "Đã hủy xác nhận; đề tài về Đã cho điểm.")
                : ScoreMapping.Outcome(c.Topic, false, "Trạng thái đề tài vừa thay đổi; tải lại.");
        }, ct);
        if (outcome.Message == TopicRules.NotFoundMessage)
            return TopicResult<ResultOutcomeDto>.Fail(TopicResultStatus.NotFound, outcome.Message);
        return outcome.Ok
            ? TopicResult<ResultOutcomeDto>.Ok(outcome, outcome.Message)
            : TopicResult<ResultOutcomeDto>.Fail(TopicResultStatus.Conflict, outcome.Message);
    }

    public Task<TopicResult<IReadOnlyList<ResultOutcomeDto>>> Handle(PublishResultsCommand request, CancellationToken ct) =>
        Batch(request.TopicIds, async c =>
        {
            if (await PublishBlocker(c, ct) is { } why) return ScoreMapping.Outcome(c.Topic, false, why);
            var now = Now;
            var history = TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, "Công bố kết quả", now, ScoreMapping.Totals(c));
            var batch = Guid.NewGuid();
            var notices = c.Students.Select(s => ScoreMapping.Notice(batch, s.Id, request.ActorId,
                $"Đã công bố kết quả khóa luận {c.Topic.Code}.", c.Topic.Id, now)).ToList();
            return await scores.TransitionAsync(c.Topic.Id, TopicStatus.Confirmed, TopicStatus.Completed, request.ActorId, now, history, notices, ct)
                ? ScoreMapping.Outcome(c.Topic, true, "Đã công bố kết quả.")
                : ScoreMapping.Outcome(c.Topic, false, "Trạng thái đề tài vừa thay đổi; tải lại.");
        }, ct);

    public Task<TopicResult<IReadOnlyList<ResultOutcomeDto>>> Handle(RemindDeviationsCommand request, CancellationToken ct)
    {
        var message = TopicRules.CleanOptional(request.Message);
        if (message?.Length > ResultRules.MaxMessageLength)
            return Task.FromResult(TopicResult<IReadOnlyList<ResultOutcomeDto>>.Fail(TopicResultStatus.Invalid,
                $"Nội dung nhắc tối đa {ResultRules.MaxMessageLength} ký tự."));
        return Batch(request.TopicIds, async c =>
        {
            // PDR-066 mục 5: chỉ nhắc người có điểm lệch, không gửi Sinh viên.
            var roles = c.Students.SelectMany(s => ResultRules.Deviations(ResultRules.ScoresOf(c.Sheets, s.Id), c.Config)).Select(d => d.Role).Distinct().ToList();
            if (c.Effective != TopicStatus.Deviation || roles.Count == 0) return ScoreMapping.Outcome(c.Topic, false, "Không có điểm lệch.");
            var now = Now;
            var all = roles.SelectMany(c.RecipientsOf).Distinct().ToList();
            // PDR-066, PDR-077: mỗi người nhận tối đa một lần cho mỗi đề tài trong một ngày Việt Nam. Đang giữ khóa dòng đề tài
            // nên hai yêu cầu nhắc cùng đề tài không cùng đọc dấu cũ.
            var key = ReminderKey(c.Topic);
            var done = (await reminders.ListSentRecipientsAsync(c.Round.Id, key, Today, ct)).ToHashSet();
            var recipients = all.Where(u => !done.Contains(u)).ToList();
            if (recipients.Count == 0)
                return ScoreMapping.Outcome(c.Topic, false, "Đã nhắc hôm nay. Mỗi người chỉ được nhắc một lần mỗi ngày cho mỗi đề tài.");
            var batch = Guid.NewGuid();
            var text = message ?? $"Giáo vụ nhắc xem lại phiếu điểm lệch của đề tài {c.Topic.Code}.";
            var notices = recipients.Select(u => ScoreMapping.Notice(batch, u, request.ActorId, text, c.Topic.Id, now)).ToList();
            var names = await topics.GetUserNamesAsync(recipients, ct);
            var history = TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, "Nhắc lệch điểm", now,
                $"Gửi {string.Join(", ", recipients.Select(u => names.GetValueOrDefault(u, "Tài khoản đã xóa")))}: {text}");
            var dispatches = recipients.Select(u => new ReminderDispatch
                { RoundId = c.Round.Id, Key = key, DueDate = Today, RecipientUserId = u, CreatedAt = now }).ToList();
            await scores.AddNoticesAsync(history, notices, dispatches, ct);
            var skipped = all.Count - recipients.Count;
            return ScoreMapping.Outcome(c.Topic, true,
                $"Đã gửi nhắc {recipients.Count} giảng viên" + (skipped > 0 ? $"; {skipped} người đã được nhắc hôm nay." : "."));
        }, ct);
    }
}
