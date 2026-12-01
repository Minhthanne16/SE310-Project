using System.Text.Json;
using Backend.Application.Evaluations;
using Backend.Application.Reviewers;
using Backend.Application.Rounds;
using Backend.Application.Submissions;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Scores;

public record GetTopicScoresQuery(Guid TopicId, Guid ViewerId, ViewerRole Role) : IRequest<TopicResult<TopicScoresDto>>;
public record SaveScoreSheetCommand(Guid ActorId, Guid TopicId, SaveScoreSheetDto Input)
    : IRequest<TopicResult<TopicScoresDto>>;
public record ConfirmResultsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds) : IRequest<TopicResult<IReadOnlyList<ResultOutcomeDto>>>;
public record UnconfirmResultCommand(Guid ActorId, Guid TopicId, string? Reason) : IRequest<TopicResult<ResultOutcomeDto>>;
public record PublishResultsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds) : IRequest<TopicResult<IReadOnlyList<ResultOutcomeDto>>>;
public record RemindDeviationsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds, string? Message)
    : IRequest<TopicResult<IReadOnlyList<ResultOutcomeDto>>>;

// Dữ liệu chấm điểm của một đề tài đọc cùng lúc (trong khóa dòng đề tài khi ghi).
internal sealed record ScoreContext(ThesisTopic Topic, ThesisRound Round, TopicStatus Effective, List<ScoreRules.Student> Students,
    Dictionary<Guid, string> StudentCodes, IReadOnlyList<ScoreSheet> Sheets, DefenseCouncil? Council)
{
    public RoundGradingConfig Config => Round.GradingConfig;
    public IReadOnlyCollection<Guid> StudentIds => Students.Select(s => s.Id).ToList();

    public Guid? GraderOf(ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => Topic.SupervisorId,
        ScoreRole.Reviewer => Topic.ReviewerId,
        ScoreRole.Chair => Council?.ChairId,
        _ => Council?.SecretaryId
    };

    // Người nhận thông báo lệch của một vai trò: lệch hội đồng gửi cả Chủ tịch và Thư ký (PDR-066 mục 4).
    public IEnumerable<Guid> RecipientsOf(ScoreRole role) => ScoreRoles.IsCouncil(role)
        ? new[] { Council?.ChairId, Council?.SecretaryId }.OfType<Guid>()
        : new[] { GraderOf(role) }.OfType<Guid>();

    public bool CouncilDeviated(Guid studentId) =>
        ScoreRules.Deviations(ScoreRules.ScoresOf(Sheets, studentId), Config).Any(d => ScoreRoles.IsCouncil(d.Role));
}

internal static class ScoreMapping
{
    // Hàng điểm rút gọn theo thành viên nhóm (đại diện trước) cho danh sách/chi tiết đề tài của Giáo vụ.
    public static List<StudentScoreRowDto> Rows(IEnumerable<GroupMemberDto> members, IReadOnlyCollection<ScoreSheet> sheets, RoundGradingConfig cfg) =>
        members.Select(m =>
        {
            var map = ScoreRules.ScoresOf(sheets, m.Id);
            return new StudentScoreRowDto
            {
                StudentId = m.Id, Code = m.Code, Name = m.Name,
                Scores = ScoreRules.Roles.ToDictionary(ScoreRoles.Label, r => map.TryGetValue(r, out var v) ? v : (decimal?)null),
                Total = ScoreRules.Final(map, cfg),
                Deviations = ScoreRules.Deviations(map, cfg).Select(d => new ScoreDeviationDto { Role = ScoreRoles.Label(d.Role), Diff = d.Diff }).ToList()
            };
        }).ToList();

    public static async Task<ScoreContext?> Load(Guid topicId, ITopicRepository topics, IRoundRepository rounds, IGroupRepository groups,
        IScoreRepository scores, DateOnly today, CancellationToken ct)
    {
        var topic = await topics.GetByIdAsync(topicId, ct);
        if (topic is null) return null;
        var round = (await rounds.GetByIdAsync(topic.RoundId, ct))!;
        var members = topic.GroupId is { } groupId && (await groups.GetGroupsAsync([groupId], ct)).GetValueOrDefault(groupId) is { } group
            ? TopicMapping.Members(group.Members, group.RepresentativeId) : [];
        var defense = await topics.GetActiveDefenseAsync(topicId, ct);
        return new ScoreContext(topic, round, TopicRules.Effective(topic, round, today),
            members.Select(m => new ScoreRules.Student(m.Id, m.Name)).ToList(), members.ToDictionary(m => m.Id, m => m.Code),
            await scores.ListByTopicsAsync([topicId], ct),
            defense?.Council is { Status: CouncilStatus.Published } council ? council : null);
    }

    public static List<ScoreItemDto> Items(ScoreSheet sheet) =>
        JsonSerializer.Deserialize<List<ScoreItemDto>>(sheet.ItemsJson, Json) ?? [];

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Notification Notice(Guid batchId, Guid recipient, Guid? sender, string text, Guid topicId, DateTime now) => new()
    {
        BatchId = batchId, RecipientUserId = recipient, SenderUserId = sender, Kind = NotificationKinds.Result,
        Text = text, Href = $"/de-tai/{topicId}", CreatedAt = now
    };

    public static ResultOutcomeDto Outcome(ThesisTopic topic, bool ok, string message) =>
        new() { TopicId = topic.Id, Code = topic.Code, Title = topic.Title, Ok = ok, Message = message };

    public static string Totals(ScoreContext c) => string.Join("; ", c.Students.Select(s =>
        ScoreRules.Final(ScoreRules.ScoresOf(c.Sheets, s.Id), c.Config) is { } total
            ? $"{c.StudentCodes[s.Id]}: {ScoreRules.Format(total)} ({ThesisGrade.Classify(total)})"
            : $"{c.StudentCodes[s.Id]}: chưa đủ điểm"));
}

public sealed class ScoreHandler(ITopicRepository topics, IRoundRepository rounds, IGroupRepository groups, IScoreRepository scores,
    IEvaluationTemplateRepository templates, IReviewerRepository reviewers, ISubmissionRepository submissions, TimeProvider clock) :
    IRequestHandler<GetTopicScoresQuery, TopicResult<TopicScoresDto>>,
    IRequestHandler<SaveScoreSheetCommand, TopicResult<TopicScoresDto>>,
    IRequestHandler<ConfirmResultsCommand, TopicResult<IReadOnlyList<ResultOutcomeDto>>>,
    IRequestHandler<UnconfirmResultCommand, TopicResult<ResultOutcomeDto>>,
    IRequestHandler<PublishResultsCommand, TopicResult<IReadOnlyList<ResultOutcomeDto>>>,
    IRequestHandler<RemindDeviationsCommand, TopicResult<IReadOnlyList<ResultOutcomeDto>>>
{
    private DateOnly Today => RoundRules.TodayVietnam(clock);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // Không đúng người được phân công (403); các lý do khác là điều kiện nghiệp vụ chưa đạt (409).
    private static readonly HashSet<string> ForbiddenMessages =
        [ScoreRules.NotSupervisorMessage, ScoreRules.NotCouncilMessage, ScoreRules.ChairOnlyOnDeviationMessage, ReviewerRules.NotReviewerMessage];

    private Task<ScoreContext?> Load(Guid topicId, CancellationToken ct) => ScoreMapping.Load(topicId, topics, rounds, groups, scores, Today, ct);

    // ---------- Xem ----------

    public async Task<TopicResult<TopicScoresDto>> Handle(GetTopicScoresQuery request, CancellationToken ct)
    {
        var c = await Load(request.TopicId, ct);
        if (c is null) return TopicResult<TopicScoresDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        return await View(c, request.ViewerId, request.Role, ct) is { } view
            ? TopicResult<TopicScoresDto>.Ok(view)
            : TopicResult<TopicScoresDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
    }

    private async Task<TopicScoresDto?> View(ScoreContext c, Guid viewerId, ViewerRole role, CancellationToken ct)
    {
        var lecturerRoles = role == ViewerRole.Lecturer ? ScoreRules.Roles.Where(r => IsMember(c, r, viewerId)).ToList() : [];
        var isStudent = role == ViewerRole.Student && c.Students.Any(s => s.Id == viewerId);
        if (role == ViewerRole.Lecturer && lecturerRoles.Count == 0 || role == ViewerRole.Student && !isStudent) return null;

        var names = await topics.GetUserNamesAsync(c.Sheets.SelectMany(s => new[] { s.GraderId, s.EnteredById })
            .Concat(ScoreRules.Roles.Select(c.GraderOf).OfType<Guid>()).Distinct().ToList(), ct);
        var templateNames = new Dictionary<Guid, string>();
        foreach (var id in c.Sheets.Select(s => s.TemplateId).Distinct())
            templateNames[id] = (await templates.GetByIdAsync(id, ct))?.Name ?? string.Empty;

        // Sinh viên chỉ thấy điểm của mình sau công bố (BUSINESS_RULES, DESIGN · Không gian đề tài).
        var visible = isStudent
            ? c.Effective == TopicStatus.Completed ? c.Students.Where(s => s.Id == viewerId).ToList() : []
            : c.Students;
        var dto = new TopicScoresDto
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
            Students = visible.Select(s => Student(c, s, names, templateNames)).ToList()
        };
        if (role == ViewerRole.AcademicAffairs)
        {
            dto.ConfirmBlocker = ScoreRules.ConfirmBlocker(c.Effective, c.Students, c.Sheets, c.Config);
            dto.PublishBlocker = await PublishBlocker(c, ct);
        }
        if (role == ViewerRole.Lecturer)
        {
            var hasFinal = (await reviewers.GetReportPresenceAsync([c.Topic.Id], ct))[c.Topic.Id].HasFinal;
            foreach (var r in ScoreRules.Roles)
            {
                var blocker = RoleBlocker(c, r, viewerId, hasFinal, null);
                var template = lecturerRoles.Contains(r) ? await TemplateFor(c, r, ct) : null;
                blocker ??= template is null ? ScoreRules.NoTemplateMessage : null;
                dto.Roles.Add(new ScoreRoleDto
                {
                    Role = ScoreRoles.Label(r),
                    Grader = c.GraderOf(r) is { } g ? names.GetValueOrDefault(g, string.Empty) : string.Empty,
                    CanEdit = blocker is null,
                    Blocker = blocker,
                    TemplateId = template?.Id,
                    TemplateName = template?.Name,
                    TemplateMaxScore = template?.MaxScore,
                    Criteria = template is null ? [] : EvaluationMapping.ToDto(template, [], []).Criteria
                });
            }
        }
        return dto;
    }

    private static StudentScoresDto Student(ScoreContext c, ScoreRules.Student s, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyDictionary<Guid, string> templateNames)
    {
        var map = ScoreRules.ScoresOf(c.Sheets, s.Id);
        var deviations = ScoreRules.Deviations(map, c.Config);
        var total = ScoreRules.Final(map, c.Config);
        return new StudentScoresDto
        {
            StudentId = s.Id,
            Code = c.StudentCodes[s.Id],
            Name = s.Name,
            Total = total,
            Grade = total is { } t ? ThesisGrade.Classify(t) : null,
            Deviations = deviations.Select(d => new ScoreDeviationDto { Role = ScoreRoles.Label(d.Role), Diff = d.Diff }).ToList(),
            Sheets = c.Sheets.Where(x => x.StudentId == s.Id).OrderBy(x => Array.IndexOf(ScoreRules.Roles, x.Role)).Select(x => new ScoreSheetDto
            {
                Role = ScoreRoles.Label(x.Role),
                Score = x.Score,
                Items = ScoreMapping.Items(x),
                Comment = x.Comment,
                Grader = names.GetValueOrDefault(x.GraderId, "Tài khoản đã xóa"),
                EnteredBy = names.GetValueOrDefault(x.EnteredById, "Tài khoản đã xóa"),
                TemplateId = x.TemplateId,
                TemplateName = templateNames.GetValueOrDefault(x.TemplateId, string.Empty),
                UpdatedAt = DateTime.SpecifyKind(x.UpdatedAt ?? x.CreatedAt, DateTimeKind.Utc),
                Deviated = deviations.Any(d => d.Role == x.Role)
            }).ToList()
        };
    }

    private static DateTime? Utc(DateTime? value) => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;

    // Người xem mang vai trò chấm này của đề tài (hội đồng: Chủ tịch hoặc Thư ký đều xem cả hai phiếu hội đồng).
    private static bool IsMember(ScoreContext c, ScoreRole role, Guid userId) => ScoreRoles.IsCouncil(role)
        ? c.Council is { } council && (council.ChairId == userId || council.SecretaryId == userId)
        : c.GraderOf(role) == userId;

    // Lý do người dùng không nhập/sửa được phiếu vai trò này; studentId null = xét chung cho đề tài.
    private static string? RoleBlocker(ScoreContext c, ScoreRole role, Guid userId, bool hasFinal, Guid? studentId)
    {
        if (ScoreRules.StatusBlocker(c.Effective) is { } statusBlocker) return statusBlocker;
        switch (role)
        {
            case ScoreRole.Supervisor:
                return c.Topic.SupervisorId == userId ? null : ScoreRules.NotSupervisorMessage;
            case ScoreRole.Reviewer:
                return ReviewerRules.ScoreBlocker(c.Topic, userId, hasFinal);
        }
        if (c.Council is not { } council || (council.ChairId != userId && council.SecretaryId != userId)) return ScoreRules.NotCouncilMessage;
        if (council.SecretaryId == userId) return null;
        // PDR-050/066: Thư ký nhập; Chủ tịch chỉ sửa khi điểm hội đồng của sinh viên đang lệch.
        var deviated = studentId is { } id ? c.CouncilDeviated(id) : c.StudentIds.Any(c.CouncilDeviated);
        return deviated && (studentId is null || c.Sheets.Any(s => s.StudentId == studentId && s.Role == role))
            ? null : ScoreRules.ChairOnlyOnDeviationMessage;
    }

    private async Task<EvaluationTemplate?> TemplateFor(ScoreContext c, ScoreRole role, CancellationToken ct)
    {
        if (c.Sheets.FirstOrDefault(s => ScoreRoles.TemplateRole(s.Role) == ScoreRoles.TemplateRole(role)) is { } used)
            return await templates.GetByIdAsync(used.TemplateId, ct);
        var assignment = await templates.GetAssignmentAsync(c.Round.Id.ToString(), ScoreRoles.TemplateRole(role), ct);
        return assignment is null ? null : await templates.GetByIdAsync(assignment.TemplateId, ct);
    }

    private async Task<string?> PublishBlocker(ScoreContext c, CancellationToken ct)
    {
        var hasThesis = (await submissions.ListThesesForTopicsAsync([c.Topic.Id], ct)).Count > 0;
        var milestone = c.Round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.Finalize);
        var closed = milestone?.EndDate is not null &&
            SubmissionRules.Window(c.Topic, milestone, SubmissionKind.Thesis, Today) == SubmissionWindow.Closed;
        return ScoreRules.PublishBlocker(c.Effective, hasThesis, c.Topic.FinalThesisSubmissionId is not null, closed);
    }

    // ---------- Nhập/sửa phiếu (P07-S01/S02) ----------

    public async Task<TopicResult<TopicScoresDto>> Handle(SaveScoreSheetCommand request, CancellationToken ct)
    {
        if (!ScoreRoles.TryParse(request.Input.Role, out var role))
            return TopicResult<TopicScoresDto>.Fail(TopicResultStatus.Invalid, "Vai trò chấm không hợp lệ.");
        if (request.Input.Items is not { } items)
            return TopicResult<TopicScoresDto>.Fail(TopicResultStatus.Invalid, "Nhập điểm các tiêu chí.");
        var comment = TopicRules.CleanOptional(request.Input.Comment);
        if (comment?.Length > ScoreRules.MaxCommentLength)
            return TopicResult<TopicScoresDto>.Fail(TopicResultStatus.Invalid, $"Nhận xét tối đa {ScoreRules.MaxCommentLength} ký tự.");
        var roundId = await scores.GetRoundIdAsync(request.TopicId, ct);
        if (roundId is null) return TopicResult<TopicScoresDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);

        var failure = await scores.WithTopicLockAsync(request.TopicId, roundId.Value, ScoreRoles.TemplateRole(role),
            () => Save(request, role, items, comment, ct), ct);
        if (failure is not null) return failure;
        var c = (await Load(request.TopicId, ct))!;
        // Trạng thái đề tài được ghi bằng câu UPDATE nên bản đang theo dõi phải đọc lại.
        await topics.ReloadAsync(c.Topic, ct);
        c = c with { Effective = TopicRules.Effective(c.Topic, c.Round, Today) };
        return TopicResult<TopicScoresDto>.Ok((await View(c, request.ActorId, ViewerRole.Lecturer, ct))!, "Đã lưu phiếu điểm");
    }

    // Chạy trong khóa dòng đề tài; trả null khi đã lưu.
    private async Task<TopicResult<TopicScoresDto>?> Save(SaveScoreSheetCommand request, ScoreRole role, List<ScoreItemDto> items,
        string? comment, CancellationToken ct)
    {
        static TopicResult<TopicScoresDto> Fail(TopicResultStatus status, string message) => TopicResult<TopicScoresDto>.Fail(status, message);
        var c = await Load(request.TopicId, ct);
        if (c is null) return Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        if (!ScoreRules.Roles.Any(r => IsMember(c, r, request.ActorId)))
            return Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        if (c.Students.All(s => s.Id != request.Input.StudentId)) return Fail(TopicResultStatus.Invalid, ScoreRules.NotGroupMemberMessage);
        var hasFinal = (await reviewers.GetReportPresenceAsync([c.Topic.Id], ct))[c.Topic.Id].HasFinal;
        if (RoleBlocker(c, role, request.ActorId, hasFinal, request.Input.StudentId) is { } blocker)
            return Fail(ForbiddenMessages.Contains(blocker) ? TopicResultStatus.Forbidden : TopicResultStatus.Conflict, blocker);
        if (await TemplateFor(c, role, ct) is not { } template) return Fail(TopicResultStatus.Conflict, ScoreRules.NoTemplateMessage);
        if (ScoreRules.Validate(template, items, out var score) is { } invalid) return Fail(TopicResultStatus.Invalid, invalid);

        // PDR-066: chặn khi chính điểm đang lưu bị lệch; điểm người khác lệch thì vẫn lưu, gắn cờ và báo người đó.
        var before = ScoreRules.ScoresOf(c.Sheets, request.Input.StudentId);
        var after = new Dictionary<ScoreRole, decimal>(before) { [role] = score };
        var deviations = ScoreRules.Deviations(after, c.Config);
        var raw = ScoreRules.Raw(after, c.Config);
        if (deviations.FirstOrDefault(d => d.Role == role) is { } own)
            return Fail(TopicResultStatus.Conflict,
                $"Điểm {ScoreRoles.Label(role)} {ScoreRules.Format(score)} lệch {ScoreRules.Format(own.Diff)} so với điểm khóa luận " +
                $"{ScoreRules.Format(Math.Round(raw!.Value, 2, MidpointRounding.AwayFromZero))} (ngưỡng {ScoreRules.Format(c.Config.DeviationThreshold)}). Sửa điểm trước khi lưu.");

        var now = Now;
        if (role == ScoreRole.Reviewer && !await scores.MarkReviewerScoredAsync(c.Topic.Id, request.ActorId, now, ct))
            return Fail(TopicResultStatus.Conflict, ScoreRules.ReviewerChangedMessage);
        if (ScoreRoles.IsCouncil(role) && !await scores.MarkCouncilScoredAsync(c.Council!.Id, request.ActorId, now, ct))
            return Fail(TopicResultStatus.Conflict, ScoreRules.CouncilChangedMessage);

        var existing = c.Sheets.FirstOrDefault(s => s.StudentId == request.Input.StudentId && s.Role == role);
        var oldScore = existing?.Score;
        var sheet = existing ?? new ScoreSheet { TopicId = c.Topic.Id, StudentId = request.Input.StudentId, Role = role, CreatedAt = now };
        sheet.TemplateId = template.Id;
        sheet.GraderId = c.GraderOf(role)!.Value;
        sheet.EnteredById = request.ActorId;
        sheet.Score = score;
        sheet.ItemsJson = JsonSerializer.Serialize(items.Select(i => new ScoreItemDto { CriterionId = i.CriterionId, Score = i.Score }), ScoreMapping.Json);
        sheet.Comment = comment;
        if (existing is not null) sheet.UpdatedAt = now;
        var sheetsAfter = c.Sheets.Where(s => s != existing).Append(sheet).ToList();
        var status = ScoreRules.Derive(c.Effective, c.StudentIds, sheetsAfter, c.Config);

        var label = ScoreRoles.Label(role);
        var code = c.StudentCodes[request.Input.StudentId];
        var detail = oldScore is not { } old
            ? $"SV {code} · {label} {ScoreRules.Format(score)}"
            : $"SV {code} · {label} {ScoreRules.Format(old)} → {ScoreRules.Format(score)}";
        if (status != c.Effective) detail += $" · Trạng thái: {TopicRules.Label(c.Effective)} → {TopicRules.Label(status)}";
        var history = new List<TopicHistoryEntry>
        {
            TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, existing is null ? $"Nhập điểm {label}" : $"Sửa điểm {label}", now, detail)
        };
        var wasDeviated = ScoreRules.Deviations(before, c.Config).Select(d => d.Role).ToHashSet();
        var batch = Guid.NewGuid();
        var name = c.Students.First(s => s.Id == request.Input.StudentId).Name;
        var notices = deviations.Where(d => !wasDeviated.Contains(d.Role))
            .SelectMany(d => c.RecipientsOf(d.Role).Select(user => (User: user, Deviation: d)))
            .Where(x => x.User != request.ActorId)
            .GroupBy(x => x.User)
            .Select(g => ScoreMapping.Notice(batch, g.Key, null,
                $"Điểm {string.Join(", ", g.Select(x => ScoreRoles.Label(x.Deviation.Role)))} của {name} ({c.Topic.Code}) lệch so với điểm khóa luận; xem lại phiếu.",
                c.Topic.Id, now))
            .ToList();
        if (notices.Count > 0)
            history.Add(TopicMapping.History(c.Topic, null, TopicHistoryCategories.Score, "Gắn cờ lệch điểm", now,
                $"SV {code} · " + string.Join(", ", deviations.Select(d => $"{ScoreRoles.Label(d.Role)} lệch {ScoreRules.Format(d.Diff)}"))));
        await scores.SaveSheetAsync(sheet, existing is null, c.Topic.Id, status, now, history, notices, ct);
        return null;
    }

    // ---------- Xác nhận, hủy xác nhận, công bố, nhắc lệch (P07-S03) ----------

    private static string? BatchError(IReadOnlyList<Guid>? ids) =>
        ids is not { Count: > 0 } ? "Chọn ít nhất một đề tài."
        : ids.Count > ScoreRules.MaxBatchSize ? $"Mỗi lần xử lý tối đa {ScoreRules.MaxBatchSize} đề tài." : null;

    private async Task<TopicResult<IReadOnlyList<ResultOutcomeDto>>> Batch(IReadOnlyList<Guid>? ids,
        Func<ScoreContext, Task<ResultOutcomeDto>> action, CancellationToken ct)
    {
        if (BatchError(ids) is { } error) return TopicResult<IReadOnlyList<ResultOutcomeDto>>.Fail(TopicResultStatus.Invalid, error);
        var outcomes = new List<ResultOutcomeDto>();
        foreach (var id in ids!.Distinct()) outcomes.Add(await One(id, action, ct));
        var ok = outcomes.Count(o => o.Ok);
        return TopicResult<IReadOnlyList<ResultOutcomeDto>>.Ok(outcomes,
            ok == outcomes.Count ? $"Đã xử lý {ok} đề tài" : $"Đã xử lý {ok}/{outcomes.Count} đề tài; {outcomes.Count - ok} đề tài bị bỏ qua");
    }

    private async Task<ResultOutcomeDto> One(Guid topicId, Func<ScoreContext, Task<ResultOutcomeDto>> action, CancellationToken ct)
    {
        var roundId = await scores.GetRoundIdAsync(topicId, ct);
        if (roundId is null) return new ResultOutcomeDto { TopicId = topicId, Ok = false, Message = TopicRules.NotFoundMessage };
        return await scores.WithTopicLockAsync(topicId, roundId.Value, null, async () =>
        {
            var c = await Load(topicId, ct);
            return c is null ? new ResultOutcomeDto { TopicId = topicId, Ok = false, Message = TopicRules.NotFoundMessage } : await action(c);
        }, ct);
    }

    public Task<TopicResult<IReadOnlyList<ResultOutcomeDto>>> Handle(ConfirmResultsCommand request, CancellationToken ct) =>
        Batch(request.TopicIds, async c =>
        {
            if (ScoreRules.ConfirmBlocker(c.Effective, c.Students, c.Sheets, c.Config) is { } why) return ScoreMapping.Outcome(c.Topic, false, why);
            var now = Now;
            var history = TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, "Xác nhận kết quả", now, ScoreMapping.Totals(c));
            return await scores.TransitionAsync(c.Topic.Id, TopicStatus.Graded, TopicStatus.Confirmed, request.ActorId, now, history, [], ct)
                ? ScoreMapping.Outcome(c.Topic, true, "Đã xác nhận kết quả.")
                : ScoreMapping.Outcome(c.Topic, false, "Trạng thái đề tài vừa thay đổi; tải lại.");
        }, ct);

    public async Task<TopicResult<ResultOutcomeDto>> Handle(UnconfirmResultCommand request, CancellationToken ct)
    {
        var reason = TopicRules.CleanOptional(request.Reason);
        if (reason is null || reason.Length > ScoreRules.MaxReasonLength)
            return TopicResult<ResultOutcomeDto>.Fail(TopicResultStatus.Invalid, $"Nhập lý do hủy xác nhận (tối đa {ScoreRules.MaxReasonLength} ký tự).");
        if (await scores.GetRoundIdAsync(request.TopicId, ct) is null)
            return TopicResult<ResultOutcomeDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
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
        if (message?.Length > ScoreRules.MaxMessageLength)
            return Task.FromResult(TopicResult<IReadOnlyList<ResultOutcomeDto>>.Fail(TopicResultStatus.Invalid,
                $"Nội dung nhắc tối đa {ScoreRules.MaxMessageLength} ký tự."));
        return Batch(request.TopicIds, async c =>
        {
            // PDR-066 mục 5: chỉ nhắc người có điểm lệch, không gửi Sinh viên.
            var roles = c.Students.SelectMany(s => ScoreRules.Deviations(ScoreRules.ScoresOf(c.Sheets, s.Id), c.Config)).Select(d => d.Role).Distinct().ToList();
            if (c.Effective != TopicStatus.Deviation || roles.Count == 0) return ScoreMapping.Outcome(c.Topic, false, "Không có điểm lệch.");
            var now = Now;
            var batch = Guid.NewGuid();
            var recipients = roles.SelectMany(c.RecipientsOf).Distinct().ToList();
            var text = message ?? $"Giáo vụ nhắc xem lại phiếu điểm lệch của đề tài {c.Topic.Code}.";
            var notices = recipients.Select(u => ScoreMapping.Notice(batch, u, request.ActorId, text, c.Topic.Id, now)).ToList();
            var names = await topics.GetUserNamesAsync(recipients, ct);
            var history = TopicMapping.History(c.Topic, request.ActorId, TopicHistoryCategories.Score, "Nhắc lệch điểm", now,
                $"Gửi {string.Join(", ", recipients.Select(u => names.GetValueOrDefault(u, "Tài khoản đã xóa")))}: {text}");
            await scores.AddNoticesAsync(history, notices, ct);
            return ScoreMapping.Outcome(c.Topic, true, $"Đã gửi nhắc {recipients.Count} giảng viên.");
        }, ct);
    }
}
