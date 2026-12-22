using Backend.Application.Councils;
using Backend.Application.Evaluations;
using Backend.Application.Reviewers;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Statistics;

// Trang chủ Giảng viên (PDR-071 mục "Trang chủ Giảng viên", G8.4): một danh sách gộp theo đợt đang diễn ra mà
// Giảng viên tham gia, mỗi dòng gắn nhãn vai trò. "Sắp hết hạn" chưa có ngưỡng được duyệt (OQ-033(d)), nên việc nào
// đang chờ cũng hiện kèm hạn của mốc, hạn gần nhất lên trước, không lọc theo ngưỡng.
public sealed record GetLecturerHomeQuery(Guid LecturerId) : IRequest<TopicResult<LecturerHomeDto>>;

public static class LecturerHomeTaskKinds
{
    public const string OutlinePending = "OutlinePending";
    public const string ProposalPending = "ProposalPending";
    public const string BelowMin = "BelowMin";
    public const string ScoreMissing = "ScoreMissing";
    public const string ScoreDeviation = "ScoreDeviation";
}

public static class LecturerHomeRoles
{
    public const string Supervisor = "HD";
    public const string Reviewer = "PB";
    public const string Committee = "HĐ";
}

public sealed class LecturerHomeRoundDto
{
    public Guid RoundId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public string? CurrentMilestoneKey { get; set; }
    // Nhãn vai trò theo cờ của đợt: HD, PB, HĐ.
    public List<string> Roles { get; set; } = [];
    // Đề tài mình hướng dẫn đang còn hiệu lực, so với mức tối thiểu/tối đa của đợt.
    public int TopicCount { get; set; }
    public int LoadMin { get; set; }
    public int LoadMax { get; set; }
}

public sealed class LecturerHomeTaskDto
{
    public string Kind { get; set; } = string.Empty;
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public string? Role { get; set; }
    public string Text { get; set; } = string.Empty;
    // yyyy-MM-dd; null khi việc không có hạn riêng.
    public string? DueDate { get; set; }
    public string Target { get; set; } = string.Empty;
}

public sealed class LecturerHomeChangeDto
{
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public Guid TopicId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime At { get; set; }
    public string Target { get; set; } = string.Empty;
}

public sealed class LecturerHomeCouncilDto
{
    public Guid CouncilId { get; set; }
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // chair | secretary
    public string MyRole { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public int TopicCount { get; set; }
    public string Target { get; set; } = string.Empty;
}

public sealed class LecturerHomeDto
{
    public List<LecturerHomeRoundDto> Rounds { get; set; } = [];
    public List<LecturerHomeTaskDto> Tasks { get; set; } = [];
    public List<LecturerHomeChangeDto> Changes { get; set; } = [];
    public List<LecturerHomeCouncilDto> Councils { get; set; } = [];
}

public sealed class GetLecturerHomeHandler(
    IRoundRepository rounds, ITopicRepository topics, IScoreSheetRepository scoreSheets, ISender sender, TimeProvider clock)
    : IRequestHandler<GetLecturerHomeQuery, TopicResult<LecturerHomeDto>>
{
    // Cửa sổ "thay đổi mới nhất", cùng giá trị tạm của trang Giáo vụ (OQ-041(a)).
    public const int ChangeDays = GetOverviewStatisticsHandler.FeedDays;
    public const int ChangeLimit = 10;

    private static readonly TopicStatus[] NotSupervised = [TopicStatus.PendingApproval, TopicStatus.Rejected, TopicStatus.Cancelled];

    public async Task<TopicResult<LecturerHomeDto>> Handle(GetLecturerHomeQuery request, CancellationToken ct)
    {
        var me = request.LecturerId;
        var today = RoundRules.TodayVietnam(clock);
        var dto = new LecturerHomeDto();
        var mine = (await rounds.ListAsync(RoundStatus.Running, program: null, normalizedSearch: null, ct))
            .Where(r => r.Participants.Any(p => p.UserId == me && p.Kind == ParticipantKind.Lecturer))
            .OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        var changes = new List<LecturerHomeChangeDto>();

        foreach (var round in mine)
        {
            var participant = round.Participants.First(p => p.UserId == me && p.Kind == ParticipantKind.Lecturer);
            var roles = new List<string>();
            if (participant.IsSupervisor) roles.Add(LecturerHomeRoles.Supervisor);
            if (participant.IsReviewer) roles.Add(LecturerHomeRoles.Reviewer);
            if (participant.IsCommittee) roles.Add(LecturerHomeRoles.Committee);

            var supervised = (await topics.ListByRoundAsync(round.Id, me, ct))
                .Where(t => !NotSupervised.Contains(t.Status)).ToList();
            var current = round.Milestones.FirstOrDefault(m => m.StartDate is { } s && m.EndDate is { } e && today >= s && today <= e);
            dto.Rounds.Add(new LecturerHomeRoundDto
            {
                RoundId = round.Id, Name = round.Name, Program = round.Program,
                CurrentMilestoneKey = current is null ? null : RoundRules.KeyName(current.Key),
                Roles = roles, TopicCount = supervised.Count, LoadMin = round.LecturerLoadMin, LoadMax = round.LecturerLoadMax
            });

            LecturerHomeTaskDto Task(string kind, string? role, string text, DateOnly? due, string target) => new()
            {
                Kind = kind, RoundId = round.Id, RoundName = round.Name, Role = role, Text = text,
                DueDate = due?.ToString("yyyy-MM-dd"), Target = target
            };
            var roundTarget = $"/gv/dot/{round.Id}";
            var gradingEnd = TopicRules.MilestoneEnd(round, MilestoneKey.Grading);

            if (participant.IsSupervisor && round.LecturerLoadMin > supervised.Count
                && TopicRules.MilestoneEnd(round, MilestoneKey.TopicSubmission) is { } submissionEnd)
                dto.Tasks.Add(Task(LecturerHomeTaskKinds.BelowMin, LecturerHomeRoles.Supervisor,
                    $"Mới có {supervised.Count}/{round.LecturerLoadMin} đề tài tối thiểu", submissionEnd, roundTarget));

            // Đề cương đã nộp, chưa duyệt.
            var supervision = (await sender.Send(new ListSupervisedTopicsQuery(me, null, round.Id), ct)).Response.Data?.Items ?? [];
            var byId = supervised.ToDictionary(t => t.Id);
            foreach (var row in supervision)
            {
                if (!byId.TryGetValue(row.TopicId, out var entity)) continue;
                var outline = row.Stages.FirstOrDefault(s => s.Kind == "Outline");
                if (entity.OutlineApprovedAt is null && outline is { State: SupervisionStageStates.Submitted or SupervisionStageStates.Late })
                    dto.Tasks.Add(Task(LecturerHomeTaskKinds.OutlinePending, LecturerHomeRoles.Supervisor,
                        $"Duyệt đề cương {row.Code}", TopicRules.MilestoneEnd(round, MilestoneKey.Outline),
                        $"/gv/dang-huong-dan?dot={round.Id}"));
                if (row.UnseenCount > 0 && await sender.Send(new GetSupervisionQuery(me, row.TopicId), ct) is { Response.Data: { } detail })
                    foreach (var e in detail.Events.Where(e => e.At >= clock.GetUtcNow().UtcDateTime.AddDays(-ChangeDays)))
                        changes.Add(new LecturerHomeChangeDto
                        {
                            RoundId = round.Id, RoundName = round.Name, TopicId = row.TopicId,
                            Text = $"{row.Code}: {e.Action}" + (e.Detail is { Length: > 0 } d ? $" ({d})" : string.Empty),
                            At = e.At, Target = $"/gv/dang-huong-dan?dot={round.Id}"
                        });
            }

            // Đề xuất của Sinh viên chờ trả lời (không có hạn riêng).
            if (participant.IsSupervisor
                && await sender.Send(new ListLecturerProposalsQuery(me, round.Id), ct) is { Response.Data: { } proposals })
            {
                var pending = proposals.Items.Count(i => i.Invitations.Any(x => x.Status == nameof(ProposalInvitationStatus.Pending)));
                if (pending > 0)
                    dto.Tasks.Add(Task(LecturerHomeTaskKinds.ProposalPending, LecturerHomeRoles.Supervisor,
                        $"{pending} đề xuất từ sinh viên chờ trả lời", null, "/gv/de-xuat"));
            }

            // Phiếu chấm của mình, theo từng đề tài mình có vai trò.
            var review = (await sender.Send(new ListMyReviewTopicsQuery(me, round.Id), ct)).Response.Data;
            var councils = (await sender.Send(new ListMyCouncilsQuery(me, round.Id), ct)).Response.Data?.Councils
                .Where(c => c.RoundId == round.Id && c.Status == CouncilRules.Label(CouncilStatus.Published)).ToList() ?? [];
            var reviewIds = review is { RoundId: { } rid } && rid == round.Id ? review.Items.Select(i => i.TopicId) : [];
            var involved = supervised.Where(t => t.GroupId is not null).Select(t => t.Id)
                .Concat(reviewIds).Concat(councils.SelectMany(c => c.Slots.Select(s => s.TopicId))).Distinct().ToList();
            foreach (var topicId in involved)
            {
                if (await scoreSheets.LoadAsync(topicId, ct) is not { } ctx) continue;
                var board = ScoreBoardBuilder.Build(ctx, me, staff: false, today);
                foreach (var group in board.Entries.Where(e => e.Grader?.Id == me).GroupBy(e => e.Role))
                {
                    var label = RoleLabel(group.Key);
                    var missing = group.Count(e => e.CanSave && e.Sheet is null);
                    if (missing > 0)
                        dto.Tasks.Add(Task(LecturerHomeTaskKinds.ScoreMissing, label,
                            $"Nhập phiếu {label} cho {ctx.Topic.Code} ({missing} sinh viên)", gradingEnd, ScoreTarget(label, round.Id)));
                    var deviated = group.Count(e => e.Sheet is not null
                        && board.Students.Any(s => s.Id == e.StudentId && s.DeviatedRoles.Contains(e.Role)));
                    if (deviated > 0)
                        dto.Tasks.Add(Task(LecturerHomeTaskKinds.ScoreDeviation, label,
                            $"Điểm {label} của {ctx.Topic.Code} lệch so với các điểm còn lại, cần xem lại", gradingEnd, ScoreTarget(label, round.Id)));
                }
            }

            foreach (var item in review?.Items ?? [])
                if (item.AssignedAt is { } at && at >= clock.GetUtcNow().UtcDateTime.AddDays(-ChangeDays) && review!.RoundId == round.Id)
                    changes.Add(new LecturerHomeChangeDto
                    {
                        RoundId = round.Id, RoundName = round.Name, TopicId = item.TopicId,
                        Text = $"{item.Code}: bạn được phân công phản biện", At = at, Target = "/gv/phan-bien"
                    });

            dto.Councils.AddRange(councils
                .Where(c => DateOnly.TryParse(c.Date, out var day) && day >= today)
                .Select(c => new LecturerHomeCouncilDto
                {
                    CouncilId = c.Id, RoundId = round.Id, RoundName = round.Name, Name = c.Name, MyRole = c.MyRole,
                    Date = c.Date, Room = c.Room, TopicCount = c.Slots.Count, Target = "/gv/hoi-dong"
                }));
        }

        dto.Tasks = dto.Tasks.OrderBy(t => t.DueDate is null).ThenBy(t => t.DueDate, StringComparer.Ordinal)
            .ThenBy(t => t.RoundName, StringComparer.Ordinal).ToList();
        dto.Changes = changes.OrderByDescending(c => c.At).Take(ChangeLimit).ToList();
        dto.Councils = dto.Councils.OrderBy(c => c.Date, StringComparer.Ordinal).ToList();
        return TopicResult<LecturerHomeDto>.Ok(dto);
    }

    private static string RoleLabel(string role) => role switch
    {
        nameof(ScoreRole.Supervisor) => LecturerHomeRoles.Supervisor,
        nameof(ScoreRole.Reviewer) => LecturerHomeRoles.Reviewer,
        _ => LecturerHomeRoles.Committee
    };

    // Phiếu HD nhập ở không gian đề tài của nhóm đang hướng dẫn; PB và HĐ có trang riêng.
    private static string ScoreTarget(string label, Guid roundId) => label switch
    {
        LecturerHomeRoles.Reviewer => "/gv/phan-bien",
        LecturerHomeRoles.Committee => "/gv/hoi-dong",
        _ => $"/gv/dang-huong-dan?dot={roundId}"
    };
}
