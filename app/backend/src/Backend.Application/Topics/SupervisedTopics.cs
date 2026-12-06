using Backend.Application.Rounds;
using Backend.Application.Scores;
using Backend.Application.Submissions;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Topics;

// "Đề tài đang hướng dẫn" của Giảng viên (PDR-079, P8): đề tài mình hướng dẫn ở mọi đợt đang diễn ra/đã kết thúc,
// chặng nộp, huy hiệu Mới (TopicSeenMarker, OQ-041(b): tạm) và số yêu cầu chỉnh sửa đang mở.
public static class SupervisionStageStates
{
    public const string Submitted = "Submitted";
    public const string Late = "Late";
    public const string NotSubmitted = "NotSubmitted";
    public const string NotOpen = "NotOpen";
}

public sealed class SupervisionStageDto
{
    public string Kind { get; set; } = string.Empty;
    public string State { get; set; } = SupervisionStageStates.NotOpen;
    public DateTime? SubmittedAt { get; set; }
    // yyyy-MM-dd, hạn thường của mốc.
    public string? DueDate { get; set; }
}

public sealed class SupervisedMemberDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // Điểm KL khi đề tài đã xác nhận/công bố; null khi chưa.
    public decimal? Total { get; set; }
}

public sealed class SupervisedTopicDto
{
    public Guid TopicId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public List<SupervisedMemberDto> Members { get; set; } = [];
    public List<SupervisionStageDto> Stages { get; set; } = [];
    public int UnseenCount { get; set; }
    public int OpenRequestCount { get; set; }
}

public sealed class SupervisedRoundDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
}

public sealed class SupervisedTopicsDto
{
    public List<SupervisedTopicDto> Items { get; set; } = [];
    public List<string> Programs { get; set; } = [];
    public List<SupervisedRoundDto> Rounds { get; set; } = [];
}

public sealed class SupervisionRequestDto
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class SupervisionEventDto
{
    public string Category { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string Actor { get; set; } = string.Empty;
    public DateTime At { get; set; }
}

// Side panel của một đề tài.
public sealed class SupervisionDetailDto
{
    public SupervisedTopicDto Topic { get; set; } = new();
    public List<SupervisionRequestDto> OpenRequests { get; set; } = [];
    public List<SupervisionEventDto> Events { get; set; } = [];
}

public sealed record ListSupervisedTopicsQuery(Guid LecturerId, string? Program, Guid? RoundId) : IRequest<TopicResult<SupervisedTopicsDto>>;
public sealed record GetSupervisionQuery(Guid LecturerId, Guid TopicId) : IRequest<TopicResult<SupervisionDetailDto>>;
public sealed record MarkTopicSeenCommand(Guid LecturerId, Guid TopicId) : IRequest<TopicResult<bool>>;

public static class SupervisionRules
{
    public const int EventLimit = 5;
    private static readonly (SubmissionKind Kind, MilestoneKey Milestone)[] Stages =
    [
        (SubmissionKind.Outline, MilestoneKey.Outline), (SubmissionKind.Midterm, MilestoneKey.Midterm),
        (SubmissionKind.Final, MilestoneKey.Final), (SubmissionKind.Thesis, MilestoneKey.Finalize)
    ];

    public static string KindName(SubmissionKind kind) => kind switch
    {
        SubmissionKind.Outline => "Outline", SubmissionKind.Midterm => "Midterm", SubmissionKind.Final => "Final", _ => "Thesis"
    };

    // Trạng thái chặng: bản mới nhất quyết định đã nộp/nộp trễ (cờ Late lúc nộp theo SubmissionRules);
    // chưa nộp thì "chưa mở" trước ngày bắt đầu mốc, còn lại "chưa nộp".
    public static List<SupervisionStageDto> StagesOf(ThesisRound round, IEnumerable<TopicSubmission> submissions, DateOnly today)
    {
        var byKind = submissions.GroupBy(s => s.Kind).ToDictionary(g => g.Key, g => g.MaxBy(s => s.VersionNo)!);
        return Stages.Select(stage =>
        {
            var milestone = round.Milestones.FirstOrDefault(m => m.Key == stage.Milestone);
            var dto = new SupervisionStageDto
            {
                Kind = KindName(stage.Kind),
                DueDate = milestone?.EndDate is { } end ? RoundRules.FormatDate(end) : null
            };
            if (byKind.TryGetValue(stage.Kind, out var latest))
            {
                dto.State = latest.Late ? SupervisionStageStates.Late : SupervisionStageStates.Submitted;
                dto.SubmittedAt = DateTime.SpecifyKind(latest.CreatedAt, DateTimeKind.Utc);
            }
            else
                dto.State = milestone?.StartDate is { } start && today >= start
                    ? SupervisionStageStates.NotSubmitted
                    : SupervisionStageStates.NotOpen;
            return dto;
        }).ToList();
    }

    // Sự kiện tính vào huy hiệu Mới: nhóm nộp bản mới (mọi chặng, kể cả nộp lại theo yêu cầu) và gửi đề xuất.
    public static bool IsNewsworthy(TopicHistoryEntry entry) =>
        (entry.Category == TopicHistoryCategories.Submission && entry.Action.StartsWith("Nộp", StringComparison.Ordinal))
        || entry.Action == TopicHistoryActions.ProposalSubmitted;
}

public sealed class SupervisedTopicsHandler(
    IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups, ISubmissionRepository submissions,
    IScoreRepository scores, TimeProvider clock) :
    IRequestHandler<ListSupervisedTopicsQuery, TopicResult<SupervisedTopicsDto>>,
    IRequestHandler<GetSupervisionQuery, TopicResult<SupervisionDetailDto>>,
    IRequestHandler<MarkTopicSeenCommand, TopicResult<bool>>
{
    private static readonly TopicStatus[] Hidden = [TopicStatus.PendingApproval, TopicStatus.Rejected, TopicStatus.Cancelled];
    private static readonly TopicStatus[] WithScore = [TopicStatus.Confirmed, TopicStatus.Completed];

    public async Task<TopicResult<SupervisedTopicsDto>> Handle(ListSupervisedTopicsQuery request, CancellationToken ct)
    {
        var mine = (await rounds.ListAsync(status: null, program: null, normalizedSearch: null, ct))
            .Where(r => r.Status != RoundStatus.Draft
                && r.Participants.Any(p => p.UserId == request.LecturerId && p.Kind == ParticipantKind.Lecturer))
            .OrderByDescending(r => r.OpenedAt ?? r.CreatedAt).ToList();
        var items = new List<SupervisedTopicDto>();
        foreach (var round in mine)
        {
            if (request.RoundId is { } id && round.Id != id) continue;
            if (!string.IsNullOrWhiteSpace(request.Program) && round.Program != request.Program) continue;
            var list = (await topics.ListByRoundAsync(round.Id, request.LecturerId, ct))
                .Where(t => t.GroupId is not null && !Hidden.Contains(t.Status)).ToList();
            items.AddRange(await Rows(round, list, request.LecturerId, ct));
        }
        return TopicResult<SupervisedTopicsDto>.Ok(new SupervisedTopicsDto
        {
            Items = items.OrderBy(i => i.Program, StringComparer.Ordinal).ThenBy(i => i.RoundName, StringComparer.Ordinal)
                .ThenBy(i => i.Code, StringComparer.Ordinal).ToList(),
            Programs = mine.Select(r => r.Program).Distinct().Order(StringComparer.Ordinal).ToList(),
            Rounds = mine.Select(r => new SupervisedRoundDto { Id = r.Id, Name = r.Name, Program = r.Program }).ToList()
        });
    }

    public async Task<TopicResult<SupervisionDetailDto>> Handle(GetSupervisionQuery request, CancellationToken ct)
    {
        var (topic, round) = await Own(request.TopicId, request.LecturerId, ct);
        if (topic is null || round is null)
            return TopicResult<SupervisionDetailDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        var row = (await Rows(round, [topic], request.LecturerId, ct)).Single();
        var open = (await submissions.ListRequestsAsync(topic.Id, ct)).Where(r => r.ResolvedAt is null)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new SupervisionRequestDto
            {
                Id = r.Id, Kind = SupervisionRules.KindName(r.Kind), Content = r.Content,
                CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc)
            }).ToList();
        var history = (await topics.ListHistoryAsync([topic.Id], cancellationToken: ct))
            .Where(h => h.Category != TopicHistoryCategories.Score)
            .OrderByDescending(h => h.CreatedAt).Take(SupervisionRules.EventLimit).ToList();
        var names = await topics.GetUserNamesAsync(history.Where(h => h.ActorUserId is not null).Select(h => h.ActorUserId!.Value).Distinct().ToList(), ct);
        return TopicResult<SupervisionDetailDto>.Ok(new SupervisionDetailDto
        {
            Topic = row,
            OpenRequests = open,
            Events = history.Select(h => new SupervisionEventDto
            {
                Category = h.Category, Action = h.Action, Detail = h.Detail,
                Actor = h.ActorUserId is { } a ? names.GetValueOrDefault(a, "Tài khoản đã xóa") : "Hệ thống",
                At = DateTime.SpecifyKind(h.CreatedAt, DateTimeKind.Utc)
            }).ToList()
        });
    }

    public async Task<TopicResult<bool>> Handle(MarkTopicSeenCommand request, CancellationToken ct)
    {
        var (topic, _) = await Own(request.TopicId, request.LecturerId, ct);
        if (topic is null) return TopicResult<bool>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        await topics.MarkSeenAsync(topic.Id, request.LecturerId, clock.GetUtcNow().UtcDateTime, ct);
        return TopicResult<bool>.Ok(true, "Đã đánh dấu đã xem");
    }

    // Chỉ đề tài mình là GVHD; đề tài của người khác trả như không tồn tại.
    private async Task<(ThesisTopic? Topic, ThesisRound? Round)> Own(Guid topicId, Guid lecturerId, CancellationToken ct)
    {
        var topic = await topics.GetByIdAsync(topicId, ct);
        if (topic is null || topic.SupervisorId != lecturerId) return (null, null);
        return (topic, await rounds.GetByIdAsync(topic.RoundId, ct));
    }

    private async Task<List<SupervisedTopicDto>> Rows(ThesisRound round, List<ThesisTopic> list, Guid lecturerId, CancellationToken ct)
    {
        if (list.Count == 0) return [];
        var ids = list.Select(t => t.Id).ToList();
        var today = RoundRules.TodayVietnam(clock);
        var members = await groups.MembersOf(list, ct);
        var versions = (await submissions.ListForTopicsAsync(ids, ct)).ToLookup(s => s.TopicId);
        var seen = await topics.GetSeenAsync(lecturerId, ids, ct);
        var news = (await topics.ListHistoryAsync(ids, cancellationToken: ct)).Where(SupervisionRules.IsNewsworthy).ToLookup(h => h.TopicId);
        var sheets = (await scores.ListByTopicsAsync(ids, ct)).ToLookup(s => s.TopicId);
        var rows = new List<SupervisedTopicDto>();
        foreach (var t in list)
        {
            var group = t.GroupId is { } g && members.TryGetValue(g, out var found) ? found.Members : [];
            var status = TopicRules.Effective(t, round, today);
            var since = seen.TryGetValue(t.Id, out var at) ? at : (DateTime?)null;
            var memberDtos = group.Select(m => new GroupMemberDto { Id = m.StudentId, Code = m.Student?.UserCode ?? string.Empty, Name = m.Student?.FullName ?? string.Empty }).ToList();
            var totals = WithScore.Contains(status)
                ? ScoreMapping.Rows(memberDtos, sheets[t.Id].ToList(), round.GradingConfig).ToDictionary(r => r.StudentId, r => r.Total)
                : [];
            rows.Add(new SupervisedTopicDto
            {
                TopicId = t.Id, Code = t.Code, Title = t.Title, Status = TopicRules.Label(status),
                RoundId = round.Id, RoundName = round.Name, Program = round.Program,
                Members = memberDtos.Select(m => new SupervisedMemberDto { Id = m.Id, Code = m.Code, Name = m.Name, Total = totals.GetValueOrDefault(m.Id) }).ToList(),
                Stages = SupervisionRules.StagesOf(round, versions[t.Id], today),
                UnseenCount = news[t.Id].Count(h => h.ActorUserId != lecturerId && (since is null || DateTime.SpecifyKind(h.CreatedAt, DateTimeKind.Utc) > since)),
                OpenRequestCount = (await submissions.ListRequestsAsync(t.Id, ct)).Count(r => r.ResolvedAt is null)
            });
        }
        return rows;
    }
}
