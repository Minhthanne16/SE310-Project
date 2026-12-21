using Backend.Application.Common;
using Backend.Application.Rounds;
using Backend.Application.Submissions;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Backend.Application.Topics;

// Đề tài của giảng viên và công bố danh sách (P03-S01, PDR-053). Giáo vụ xem mọi đề tài của đợt;
// GVHD thêm/sửa/xóa đề tài của mình; sinh viên chỉ xem danh sách đã công bố của đợt mình thuộc.
public enum ViewerRole { Student, Lecturer, AcademicAffairs }

public record ListMyTopicsQuery(Guid LecturerId, Guid RoundId) : IRequest<TopicResult<LecturerTopicsDto>>;
public record CreateTopicCommand(Guid LecturerId, TopicInputDto Topic) : IRequest<TopicResult<TopicDto>>;
public record UpdateTopicCommand(Guid LecturerId, Guid TopicId, TopicInputDto Topic) : IRequest<TopicResult<TopicDto>>;
public record DeleteTopicCommand(Guid LecturerId, Guid TopicId) : IRequest<TopicResult<bool>>;
public record ListRoundTopicsQuery(Guid RoundId) : IRequest<TopicResult<RoundTopicsDto>>;
public record ListPublishedTopicsQuery(Guid StudentId, Guid RoundId) : IRequest<TopicResult<RoundTopicsDto>>;
public record GetTopicQuery(Guid TopicId, Guid ViewerId, ViewerRole Role) : IRequest<TopicResult<TopicDetailDto>>;

public enum TopicResultStatus { Ok, Created, NotFound, Forbidden, Conflict, Invalid, Unavailable }

public sealed record TopicResult<T>(TopicResultStatus Status, ApiResponse<T> Response)
{
    public static TopicResult<T> Ok(T data, string message = "Thao tác thành công") => new(TopicResultStatus.Ok, ApiResponse<T>.Ok(data, message));
    public static TopicResult<T> Created(T data, string message) => new(TopicResultStatus.Created, ApiResponse<T>.Ok(data, message));
    public static TopicResult<T> Fail(TopicResultStatus status, string message) => new(status, ApiResponse<T>.Fail(message));
}

internal sealed class TopicInputValidator : AbstractValidator<TopicInputDto>
{
    public TopicInputValidator()
    {
        RuleFor(x => TopicRules.Clean(x.Title)).NotEmpty().WithMessage("Nhập tên đề tài.")
            .MaximumLength(TopicRules.MaxTitleLength).WithMessage($"Tên đề tài tối đa {TopicRules.MaxTitleLength} ký tự.")
            .OverridePropertyName("title");
        RuleFor(x => TopicRules.Clean(x.Field)).NotEmpty().WithMessage("Chọn lĩnh vực.")
            .MaximumLength(TopicRules.MaxFieldLength).WithMessage($"Lĩnh vực tối đa {TopicRules.MaxFieldLength} ký tự.")
            .OverridePropertyName("field");
        RuleFor(x => TopicRules.Clean(x.Description)).NotEmpty().WithMessage("Nhập mô tả đề tài.")
            .MaximumLength(TopicRules.MaxDescriptionLength).WithMessage($"Mô tả tối đa {TopicRules.MaxDescriptionLength} ký tự.")
            .OverridePropertyName("description");
        RuleFor(x => TopicRules.Clean(x.Requirements))
            .MaximumLength(TopicRules.MaxRequirementsLength).WithMessage($"Yêu cầu tối đa {TopicRules.MaxRequirementsLength} ký tự.")
            .OverridePropertyName("requirements");
    }
}

public sealed class CreateTopicValidator : AbstractValidator<CreateTopicCommand>
{
    public CreateTopicValidator() => RuleFor(x => x.Topic).SetValidator(new TopicInputValidator());
}

public sealed class UpdateTopicValidator : AbstractValidator<UpdateTopicCommand>
{
    public UpdateTopicValidator() => RuleFor(x => x.Topic).SetValidator(new TopicInputValidator());
}

internal static class TopicMapping
{
    // Khối Cần xử lý và bộ lọc "nộp trễ" (PDR-079, OQ-041(c): tạm): bản mới nhất của một chặng nộp trễ
    // mà GVHD chưa nhận xét/duyệt bản đó; GV xử lý xong thì hết.
    public static bool LateUnreviewed(IEnumerable<TopicSubmission> submissions) =>
        submissions.GroupBy(s => s.Kind)
            .Select(g => g.OrderByDescending(s => s.VersionNo).First())
            .Any(s => s.Late && s.ReviewedAt is null);

    public static TopicDto FillThesis(TopicDto dto, ThesisTopic topic, ThesisRound round, DateOnly today,
        IEnumerable<TopicSubmission> submissions)
    {
        var all = submissions.ToList();
        var versions = all.Where(s => s.Kind == SubmissionKind.Final).ToList();
        dto.ThesisVersionCount = versions.Count;
        // Đề tài chốt trước PDR-090 có con trỏ tới bản Thesis cũ, vẫn tính là đã chốt.
        dto.FinalLockedVersionNo = all.FirstOrDefault(s => s.Id == topic.FinalThesisSubmissionId)?.VersionNo;
        dto.ThesisWaitingException = topic.GroupId is not null && versions.Count == 0 &&
            topic.Status is not (TopicStatus.Ineligible or TopicStatus.Completed) &&
            round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.Final) is { EndDate: { } } milestone &&
            SubmissionRules.Window(topic, milestone, SubmissionKind.Final, today) == SubmissionWindow.Closed;
        return dto;
    }

    public static TopicDto Fill(TopicDto dto, ThesisTopic topic, ThesisRound round, DateOnly today, bool viewerIsSupervisor,
        IReadOnlyDictionary<Guid, ThesisGroup>? groups = null, bool showReviewer = true)
    {
        dto.Id = topic.Id;
        dto.RoundId = topic.RoundId;
        dto.Code = topic.Code;
        dto.Title = topic.Title;
        dto.Field = topic.Field;
        dto.Description = topic.Description;
        dto.Requirements = topic.Requirements;
        dto.Supervisor = new TopicPersonDto
        {
            Id = topic.SupervisorId,
            Code = topic.Supervisor?.UserCode ?? string.Empty,
            Name = topic.Supervisor?.FullName ?? string.Empty
        };
        dto.Reviewer = showReviewer && topic.ReviewerId is { } reviewerId
            ? new TopicPersonDto { Id = reviewerId, Code = topic.Reviewer?.UserCode ?? string.Empty, Name = topic.Reviewer?.FullName ?? string.Empty }
            : null;
        dto.Source = TopicRules.SourceLabel(topic.Source);
        dto.Status = TopicRules.Label(TopicRules.Effective(topic, round, today));
        dto.CreatedAt = DateTime.SpecifyKind(topic.CreatedAt, DateTimeKind.Utc);
        dto.UpdatedAt = topic.UpdatedAt is { } updated ? DateTime.SpecifyKind(updated, DateTimeKind.Utc) : null;
        dto.CanEdit = viewerIsSupervisor ? TopicRules.EditScope(round, today) : TopicEditScopes.None;
        dto.CanDelete = viewerIsSupervisor && TopicRules.CanDelete(round, today);
        dto.OutlineApprovedAt = topic.OutlineApprovedAt is { } approved ? DateTime.SpecifyKind(approved, DateTimeKind.Utc) : null;
        dto.Group = topic.GroupId is { } groupId && groups?.GetValueOrDefault(groupId) is { } group
            ? Members(group.Members, group.RepresentativeId)
            : [];
        return dto;
    }

    public static List<GroupMemberDto> Members(IEnumerable<GroupMember> list, Guid representativeId) => list
        .OrderByDescending(m => m.StudentId == representativeId).ThenBy(m => m.Student?.UserCode)
        .Select(m => new GroupMemberDto
        {
            Id = m.StudentId,
            Code = m.Student?.UserCode ?? string.Empty,
            Name = m.Student?.FullName ?? string.Empty,
            ClassName = m.Student?.ClassName ?? string.Empty,
            Representative = m.StudentId == representativeId
        }).ToList();

    public static TopicDto ToDto(ThesisTopic topic, ThesisRound round, DateOnly today, bool viewerIsSupervisor,
        IReadOnlyDictionary<Guid, ThesisGroup>? groups = null, bool showReviewer = true) =>
        Fill(new TopicDto(), topic, round, today, viewerIsSupervisor, groups, showReviewer);

    public static Task<IReadOnlyDictionary<Guid, ThesisGroup>> MembersOf(
        this IGroupRepository groups, IEnumerable<ThesisTopic> topics, CancellationToken cancellationToken) =>
        groups.GetGroupsAsync(topics.Where(t => t.GroupId is not null).Select(t => t.GroupId!.Value).Distinct().ToList(), cancellationToken);

    public static TopicHistoryEntry History(ThesisTopic topic, Guid? actorId, string category, string action, DateTime now, string? detail = null) => new()
    {
        TopicId = topic.Id,
        ActorUserId = actorId,
        Category = category,
        Action = action,
        Detail = detail,
        CreatedAt = now
    };

    public static bool IsLecturerOf(ThesisRound round, Guid userId) =>
        round.Participants.Any(p => p.UserId == userId && p.Kind == ParticipantKind.Lecturer && p.IsSupervisor);

    // PDR-070 mục 3: phân công phản biện và lập hội đồng xét đúng cờ vai trò; không dùng IsLecturerOf (cờ Hướng dẫn).
    public static bool IsReviewerOf(ThesisRound round, Guid userId) =>
        round.Participants.Any(p => p.UserId == userId && p.Kind == ParticipantKind.Lecturer && p.IsReviewer);

    public static bool IsCommitteeOf(ThesisRound round, Guid userId) =>
        round.Participants.Any(p => p.UserId == userId && p.Kind == ParticipantKind.Lecturer && p.IsCommittee);

    // Lý do repository từ chối ghi sau khi đã khóa đợt: hết hạn GV gửi, hoặc đợt vừa công bố/đóng.
    public static string WriteBlocked(ThesisRound round, TimeProvider clock, string publishedMessage) =>
        TopicRules.SubmissionClosed(round, RoundRules.TodayVietnam(clock)) ? TopicRules.SubmissionClosedMessage : publishedMessage;

    public static bool IsStudentOf(ThesisRound round, Guid userId) =>
        round.Participants.Any(p => p.UserId == userId && p.Kind == ParticipantKind.Student);
}

public sealed class ListMyTopicsHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups,
    IOutlineRepository outlines, TimeProvider clock)
    : IRequestHandler<ListMyTopicsQuery, TopicResult<LecturerTopicsDto>>
{
    public async Task<TopicResult<LecturerTopicsDto>> Handle(ListMyTopicsQuery request, CancellationToken cancellationToken)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, cancellationToken);
        if (round is null || round.Status == RoundStatus.Draft)
            return TopicResult<LecturerTopicsDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (!TopicMapping.IsLecturerOf(round, request.LecturerId))
            return TopicResult<LecturerTopicsDto>.Fail(TopicResultStatus.Forbidden, TopicRules.NotRoundLecturerMessage);

        var today = RoundRules.TodayVietnam(clock);
        var all = await topics.ListByRoundAsync(round.Id, cancellationToken: cancellationToken);
        // Đề xuất còn chờ hoặc bị từ chối nằm ở tab Đề xuất (PDR-092): GVHD tạm của đề xuất gửi nhiều GV chưa phải GVHD thật.
        var mine = all.Where(t => t.SupervisorId == request.LecturerId && TopicRules.CountsTowardLoad(t)).ToList();
        var members = await groups.MembersOf(mine, cancellationToken);
        var summaries = await outlines.SummaryAsync(mine.Where(t => t.GroupId is not null).Select(t => t.Id).ToList(), cancellationToken);
        var result = new LecturerTopicsDto
        {
            Round = TopicRules.RoundInfo(round, today, forLecturer: true),
            Items = mine.Select(t =>
            {
                var dto = TopicMapping.ToDto(t, round, today, viewerIsSupervisor: true, members);
                if (summaries.TryGetValue(t.Id, out var s))
                    dto.Outline = new OutlineSummaryDto
                    {
                        Versions = s.Versions,
                        OpenRequests = s.OpenRequests,
                        AwaitingReview = s.AwaitingReview && t.OutlineApprovedAt is null
                    };
                return dto;
            }).ToList(),
            Load = TopicRules.Load(request.LecturerId, all, round)
        };
        await ReservationPlanner.FillAsync(result.Items, round, today, withNames: true, topics, cancellationToken);
        return TopicResult<LecturerTopicsDto>.Ok(result);
    }
}

public sealed class CreateTopicHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups, TimeProvider clock)
    : IRequestHandler<CreateTopicCommand, TopicResult<TopicDto>>
{
    public async Task<TopicResult<TopicDto>> Handle(CreateTopicCommand request, CancellationToken cancellationToken)
    {
        var round = await rounds.GetByIdAsync(request.Topic.RoundId, cancellationToken);
        if (round is null || round.Status == RoundStatus.Draft)
            return TopicResult<TopicDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (!TopicMapping.IsLecturerOf(round, request.LecturerId))
            return TopicResult<TopicDto>.Fail(TopicResultStatus.Forbidden, TopicRules.NotRoundLecturerMessage);
        var today = RoundRules.TodayVietnam(clock);
        if (TopicRules.SubmitBlocker(round, today) is { } blocker)
            return TopicResult<TopicDto>.Fail(TopicResultStatus.Conflict, blocker);
        var plan = await ReservationPlanner.PlanAsync(round, null, request.Topic.ReservedStudentIds ?? [], today, topics, groups, cancellationToken);
        if (plan.FailStatus is { } failStatus) return TopicResult<TopicDto>.Fail(failStatus, plan.FailMessage!);

        var now = clock.GetUtcNow().UtcDateTime;
        var topic = new ThesisTopic
        {
            RoundId = round.Id,
            Title = TopicRules.Clean(request.Topic.Title),
            Field = TopicRules.Clean(request.Topic.Field),
            Description = TopicRules.Clean(request.Topic.Description),
            Requirements = TopicRules.CleanOptional(request.Topic.Requirements),
            SupervisorId = request.LecturerId,
            Source = TopicSource.Lecturer,
            Status = TopicStatus.NotRegistered,
            CreatedAt = now
        };
        topic.History.Add(TopicMapping.History(topic, request.LecturerId, TopicHistoryCategories.Status, TopicHistoryActions.LecturerSubmitted, now));
        // Đợt vừa được công bố (hoặc đóng, hết hạn gửi) giữa lúc kiểm tra và lưu: không thêm đề tài (B01).
        var capacityLost = false;
        if (!await topics.AddAsync(topic, () => RoundRules.TodayVietnam(clock), async () =>
                !(capacityLost = !await ReservationPlanner.ApplyAsync(plan, round, topic, request.LecturerId, now, today, topics, cancellationToken)),
                cancellationToken))
            return TopicResult<TopicDto>.Fail(TopicResultStatus.Conflict, capacityLost
                ? ReservationPlanner.CapacityChangedMessage
                : TopicMapping.WriteBlocked(round, clock, TopicRules.PublishedNoAddMessage));

        var saved = (await topics.GetByIdAsync(topic.Id, cancellationToken))!;
        var all = await topics.ListByRoundAsync(round.Id, cancellationToken: cancellationToken);
        var load = TopicRules.Load(request.LecturerId, all, round);
        // Vượt mức chỉ cảnh báo, không chặn (BUSINESS_RULES).
        var message = load.Level == "over"
            ? $"Đã gửi đề tài. Lưu ý: bạn đang có {load.Count} đề tài, vượt mức tối đa {load.Max} đề tài của đợt."
            : "Đã gửi đề tài";
        var dto = TopicMapping.ToDto(saved, round, today, viewerIsSupervisor: true);
        await ReservationPlanner.FillAsync([dto], round, today, withNames: true, topics, cancellationToken);
        if (plan.Warnings.Count > 0) dto.Warnings = plan.Warnings;
        return TopicResult<TopicDto>.Created(dto, message);
    }
}

public sealed class UpdateTopicHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups, TimeProvider clock)
    : IRequestHandler<UpdateTopicCommand, TopicResult<TopicDto>>
{
    private static readonly (string Label, Func<ThesisTopic, string?> Get)[] Fields =
    [
        ("Tên đề tài", t => t.Title),
        ("Lĩnh vực", t => t.Field),
        ("Mô tả", t => t.Description),
        ("Yêu cầu", t => t.Requirements)
    ];

    public async Task<TopicResult<TopicDto>> Handle(UpdateTopicCommand request, CancellationToken cancellationToken)
    {
        var topic = await topics.GetByIdAsync(request.TopicId, cancellationToken);
        if (topic is null)
            return TopicResult<TopicDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        if (topic.SupervisorId != request.LecturerId)
            return TopicResult<TopicDto>.Fail(TopicResultStatus.Forbidden, TopicRules.NotSupervisorMessage);
        var round = (await rounds.GetByIdAsync(topic.RoundId, cancellationToken))!;
        var today = RoundRules.TodayVietnam(clock);

        var title = TopicRules.Clean(request.Topic.Title);
        var field = TopicRules.Clean(request.Topic.Field);
        if (TopicRules.EditBlocker(round, today) is { } blocker)
            return TopicResult<TopicDto>.Fail(TopicResultStatus.Conflict, blocker);

        var plan = request.Topic.ReservedStudentIds is { } reserved
            ? await ReservationPlanner.PlanAsync(round, topic, reserved, today, topics, groups, cancellationToken)
            : new ReservationPlan(null, null, [], [], []);
        if (plan.FailStatus is { } failStatus) return TopicResult<TopicDto>.Fail(failStatus, plan.FailMessage!);

        var before = Fields.Select(f => f.Get(topic)).ToArray();
        topic.Title = title;
        topic.Field = field;
        topic.Description = TopicRules.Clean(request.Topic.Description);
        topic.Requirements = TopicRules.CleanOptional(request.Topic.Requirements);
        var changes = Fields
            .Select((f, i) => (f.Label, Before: before[i], After: f.Get(topic)))
            .Where(c => c.Before != c.After)
            .Select(c => $"{c.Label}: {c.Before ?? "(trống)"} → {c.After ?? "(trống)"}")
            .ToList();
        if (changes.Count > 0 || plan.Changed)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            if (changes.Count > 0)
            {
                topic.UpdatedAt = now;
                topic.History.Add(TopicMapping.History(topic, request.LecturerId, TopicHistoryCategories.Content, "Sửa đề tài", now,
                    string.Join("; ", changes)));
            }
            // Nội dung và lời mời cùng một transaction: trả 409 thì không còn thay đổi nào được lưu.
            var capacityLost = false;
            if (!await topics.SaveUnpublishedAsync(round.Id, () => RoundRules.TodayVietnam(clock), async () =>
                    !(capacityLost = !await ReservationPlanner.ApplyAsync(plan, round, topic, request.LecturerId, now, today, topics, cancellationToken)),
                    cancellationToken))
                return TopicResult<TopicDto>.Fail(TopicResultStatus.Conflict, capacityLost
                    ? ReservationPlanner.CapacityChangedMessage
                    : TopicMapping.WriteBlocked(round, clock, TopicRules.PublishedReadOnlyMessage));
        }
        var members = await groups.MembersOf([topic], cancellationToken);
        var dto = TopicMapping.ToDto(topic, round, today, viewerIsSupervisor: true, members);
        await ReservationPlanner.FillAsync([dto], round, today, withNames: true, topics, cancellationToken);
        if (plan.Warnings.Count > 0) dto.Warnings = plan.Warnings;
        return TopicResult<TopicDto>.Ok(dto, changes.Count > 0 || plan.Changed ? "Đã lưu đề tài" : "Không có thay đổi");
    }
}

public sealed class DeleteTopicHandler(IRoundRepository rounds, ITopicRepository topics, TimeProvider clock)
    : IRequestHandler<DeleteTopicCommand, TopicResult<bool>>
{
    public async Task<TopicResult<bool>> Handle(DeleteTopicCommand request, CancellationToken cancellationToken)
    {
        var topic = await topics.GetByIdAsync(request.TopicId, cancellationToken);
        if (topic is null)
            return TopicResult<bool>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        if (topic.SupervisorId != request.LecturerId)
            return TopicResult<bool>.Fail(TopicResultStatus.Forbidden, TopicRules.NotSupervisorMessage);
        var round = (await rounds.GetByIdAsync(topic.RoundId, cancellationToken))!;
        if (TopicRules.EditBlocker(round, RoundRules.TodayVietnam(clock)) is { } blocker)
            return TopicResult<bool>.Fail(TopicResultStatus.Conflict, blocker);

        // Trước công bố sinh viên chưa thấy và chưa có nhóm nên xóa hẳn cùng lịch sử của đề tài (PDR-053).
        // Lời mời giữ chỗ đang chờ bị hủy theo (PDR-068) và sinh viên được báo.
        var pending = (await topics.ListReservationsAsync([topic.Id], cancellationToken))
            .Where(r => r.Status == ReservationStatus.Pending).ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        var notices = pending.Select(r => new Notification
        {
            BatchId = topic.Id, RecipientUserId = r.StudentId, SenderUserId = request.LecturerId,
            Kind = NotificationKinds.Reservation, CreatedAt = now,
            Text = $"Đề tài “{topic.Title}” đã bị xóa nên lời mời giữ chỗ của bạn bị hủy.", Href = RoundMapping.StudentRoundHref(topic.RoundId, "de-tai")
        }).ToList();
        return await topics.DeleteAsync(topic, () => RoundRules.TodayVietnam(clock), notices, cancellationToken)
            ? TopicResult<bool>.Ok(true, "Đã xóa đề tài")
            : TopicResult<bool>.Fail(TopicResultStatus.Conflict,
                TopicMapping.WriteBlocked(round, clock, TopicRules.PublishedNoDeleteMessage));
    }
}

public sealed class ListRoundTopicsHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups,
    ISubmissionRepository submissions, IScoreRepository scores, TimeProvider clock)
    : IRequestHandler<ListRoundTopicsQuery, TopicResult<RoundTopicsDto>>
{
    public async Task<TopicResult<RoundTopicsDto>> Handle(ListRoundTopicsQuery request, CancellationToken cancellationToken)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, cancellationToken);
        if (round is null)
            return TopicResult<RoundTopicsDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        var today = RoundRules.TodayVietnam(clock);
        var all = await topics.ListByRoundAsync(round.Id, cancellationToken: cancellationToken);
        var visible = all.Where(t => t.Status != TopicStatus.Cancelled).ToList();
        var members = await groups.MembersOf(visible, cancellationToken);
        var versions = (await submissions.ListForTopicsAsync(visible.Select(t => t.Id).ToList(), cancellationToken))
            .ToLookup(s => s.TopicId);
        var councils = await topics.GetActiveCouncilNamesAsync(visible.Select(t => t.Id).ToList(), cancellationToken);
        var sheets = (await scores.ListByTopicsAsync(visible.Select(t => t.Id).ToList(), cancellationToken)).ToLookup(s => s.TopicId);
        var items = visible.Select(t =>
            {
                var dto = TopicMapping.FillThesis(TopicMapping.ToDto(t, round, today, viewerIsSupervisor: false, members), t, round, today,
                    versions[t.Id]);
                dto.LateUnreviewed = TopicMapping.LateUnreviewed(versions[t.Id]);
                dto.Scores = Backend.Application.Scores.ScoreMapping.Rows(dto.Group, sheets[t.Id].ToList(), round.GradingConfig);
                dto.Council = councils.GetValueOrDefault(t.Id);
                return dto;
            }).ToList();
        // Tab Sinh viên lọc loc=giu-cho theo danh sách này.
        await ReservationPlanner.FillAsync(items, round, today, withNames: true, topics, cancellationToken);
        return TopicResult<RoundTopicsDto>.Ok(new RoundTopicsDto
        {
            Round = TopicRules.RoundInfo(round, today, forLecturer: false),
            Items = items,
            Loads = RoundMapping.LecturerIdsForSupervisor(round).Select(id => TopicRules.Load(id, all, round)).ToList()
        });
    }
}

public sealed class ListPublishedTopicsHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups, TimeProvider clock)
    : IRequestHandler<ListPublishedTopicsQuery, TopicResult<RoundTopicsDto>>
{
    public async Task<TopicResult<RoundTopicsDto>> Handle(ListPublishedTopicsQuery request, CancellationToken cancellationToken)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, cancellationToken);
        if (round is null || round.Status == RoundStatus.Draft)
            return TopicResult<RoundTopicsDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (!TopicMapping.IsStudentOf(round, request.StudentId))
            return TopicResult<RoundTopicsDto>.Fail(TopicResultStatus.Forbidden, TopicRules.NotRoundStudentMessage);
        if (round.TopicsPublishedAt is null)
            return TopicResult<RoundTopicsDto>.Fail(TopicResultStatus.Conflict, TopicRules.NotPublishedMessage);

        var today = RoundRules.TodayVietnam(clock);
        var all = await topics.ListByRoundAsync(round.Id, cancellationToken: cancellationToken);
        var published = all.Where(t => t.Source == TopicSource.Lecturer).ToList();
        var members = await groups.MembersOf(published, cancellationToken);
        var publishedDefenses = await topics.GetPublishedDefenseTopicIdsAsync(published.Select(t => t.Id).ToList(), cancellationToken);
        // Đề xuất của sinh viên khác (chờ duyệt, bị từ chối) không thuộc danh sách công bố.
        // Sinh viên không thấy thành viên nhóm khác; GVPB chỉ hiện sau khi lượt bảo vệ công bố (PDR-085, B03).
        var items = published.Select(t => TopicMapping.ToDto(t, round, today, viewerIsSupervisor: false, showReviewer: publishedDefenses.Contains(t.Id))).ToList();
        var counts = published.ToDictionary(t => t.Id,
            t => t.GroupId is { } g && members.TryGetValue(g, out var group) ? group.Members.Count : 0);
        // PDR-068 mục 5: số chỗ đã giữ và còn trống.
        await ReservationPlanner.FillAsync(items, round, today, withNames: false, topics, cancellationToken, counts);
        return TopicResult<RoundTopicsDto>.Ok(new RoundTopicsDto
        {
            Round = TopicRules.RoundInfo(round, today, forLecturer: false),
            Items = items
        });
    }
}

public sealed class GetTopicHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups,
    IOutlineRepository outlines, ISubmissionRepository submissions, IScoreRepository scores, TimeProvider clock)
    : IRequestHandler<GetTopicQuery, TopicResult<TopicDetailDto>>
{
    public async Task<TopicResult<TopicDetailDto>> Handle(GetTopicQuery request, CancellationToken cancellationToken)
    {
        var topic = await topics.GetByIdAsync(request.TopicId, cancellationToken);
        if (topic is null)
            return TopicResult<TopicDetailDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        var round = (await rounds.GetByIdAsync(topic.RoundId, cancellationToken))!;

        var isSupervisor = request.Role == ViewerRole.Lecturer && topic.SupervisorId == request.ViewerId;
        // GVPB hiện tại chỉ xem (PDR-062); GVPB cũ sau khi bị đổi không còn thấy đề tài.
        var isReviewer = request.Role == ViewerRole.Lecturer && topic.ReviewerId == request.ViewerId;
        // Chủ tịch/Thư ký của hội đồng có lượt bảo vệ chưa hủy của đề tài (kể cả Nháp, PDR-085): chỉ xem.
        var defense = await topics.GetActiveDefenseAsync(topic.Id, cancellationToken);
        var isCouncil = request.Role == ViewerRole.Lecturer && defense?.Council is { Status: not CouncilStatus.Cancelled } council
            && (council.ChairId == request.ViewerId || council.SecretaryId == request.ViewerId);
        var members = await groups.MembersOf([topic], cancellationToken);
        var ownGroup = members.Values.Any(g => g.Members.Any(m => m.StudentId == request.ViewerId));
        var allowed = request.Role switch
        {
            ViewerRole.AcademicAffairs => true,
            ViewerRole.Lecturer => isSupervisor || isReviewer || isCouncil,
            _ => round.TopicsPublishedAt is not null && TopicMapping.IsStudentOf(round, request.ViewerId)
                && (topic.Source == TopicSource.Lecturer || ownGroup)
        };
        // Không tiết lộ đề tài người xem không có quyền: trả như không tồn tại.
        if (!allowed)
            return TopicResult<TopicDetailDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);

        var today = RoundRules.TodayVietnam(clock);
        // Sinh viên chỉ thấy thành viên khi đề tài là của nhóm mình và chỉ thấy GVPB sau khi lượt bảo vệ công bố (PDR-085, B03).
        var showReviewer = request.Role != ViewerRole.Student || defense?.PublishedAt is not null;
        var detail = (TopicDetailDto)TopicMapping.Fill(new TopicDetailDto(), topic, round, today, isSupervisor,
            request.Role != ViewerRole.Student || ownGroup ? members : null, showReviewer);
        detail.Round = new TopicDetailRoundDto
        {
            Id = round.Id,
            Name = round.Name,
            Status = RoundRules.Label(round.Status)
        };
        detail.Supervisor.Email = string.IsNullOrWhiteSpace(topic.Supervisor?.Email) ? null : topic.Supervisor.Email;
        // QA-13: sinh viên cần biết đề tài đang được giữ chỗ để khóa nút ghi danh (máy chủ trả 409).
        if (request.Role == ViewerRole.Student && topic.Source == TopicSource.Lecturer)
            await ReservationPlanner.FillAsync(new TopicDto[] { detail }, round, today, withNames: false, topics, cancellationToken,
                new Dictionary<Guid, int>
                {
                    [topic.Id] = topic.GroupId is { } g && members.TryGetValue(g, out var held) ? held.Members.Count : 0
                });
        if (topic.GroupId is { } groupId && members.TryGetValue(groupId, out var group))
        {
            var studentEmails = group.Members.ToDictionary(
                m => m.StudentId,
                m => string.IsNullOrWhiteSpace(m.Student?.Email) ? null : m.Student.Email);
            foreach (var memberDto in detail.Group)
            {
                if (request.Role == ViewerRole.AcademicAffairs || isSupervisor || memberDto.Id == request.ViewerId)
                {
                    memberDto.Email = studentEmails.GetValueOrDefault(memberDto.Id);
                }
                else
                {
                    memberDto.Email = null;
                }
            }
        }
        if (defense?.Council is { } defenseCouncil && (request.Role == ViewerRole.AcademicAffairs || isCouncil || isReviewer
                || (defense.PublishedAt is not null && (isSupervisor || ownGroup))))
            detail.Defense = await DefenseOf(defense, defenseCouncil, cancellationToken);
        if (request.Role == ViewerRole.AcademicAffairs || isSupervisor || isReviewer || isCouncil || ownGroup)
            TopicMapping.FillThesis(detail, topic, round, today,
                await submissions.ListReportsAsync(topic.Id, cancellationToken));
        if (request.Role != ViewerRole.Student || (topic.Source == TopicSource.StudentProposal && ownGroup))
        {
            var names = await topics.GetUserNamesAsync(
                topic.History.Where(h => h.ActorUserId is not null).Select(h => h.ActorUserId!.Value).Distinct().ToList(), cancellationToken);
            // Mục loại Điểm không bao giờ trả cho sinh viên; mục phân công phản biện ẩn trước khi lượt bảo vệ công bố (PDR-085, B03).
            detail.History = topic.History
                .Where(h => request.Role != ViewerRole.Student || (h.Category != TopicHistoryCategories.Score && (showReviewer || h.Category != TopicHistoryCategories.Assignment)))
                .OrderByDescending(h => h.CreatedAt)
                .Select(h => new TopicHistoryDto
                {
                    Id = h.Id,
                    At = DateTime.SpecifyKind(h.CreatedAt, DateTimeKind.Utc),
                    Actor = h.ActorUserId is { } actor ? names.GetValueOrDefault(actor, "Tài khoản đã xóa") : "Hệ thống",
                    Category = h.Category,
                    Action = h.Action,
                    Detail = h.Detail
                }).ToList();
        }
        // Lời mời đề xuất (PDR-092): nhóm, Giáo vụ và GVHD xem ở tab Tổng quan của không gian đề tài.
        if (topic.Source == TopicSource.StudentProposal && (request.Role == ViewerRole.AcademicAffairs || isSupervisor || ownGroup))
            detail.Invitations = ProposalMapping.Invitations(topic);
        if (request.Role == ViewerRole.AcademicAffairs)
            detail.Scores = Backend.Application.Scores.ScoreMapping.Rows(detail.Group, await scores.ListByTopicsAsync([topic.Id], cancellationToken),
                round.GradingConfig);
        // Phiên bản bài nộp: người liên quan tới đề tài (Giáo vụ, GVHD, GVPB, hội đồng, thành viên nhóm).
        if (request.Role == ViewerRole.AcademicAffairs || isSupervisor || isReviewer || isCouncil || ownGroup)
        {
            var submissions = await outlines.ListSubmissionsAsync(topic.Id, cancellationToken);
            var submitters = await topics.GetUserNamesAsync(submissions.Select(x => x.SubmittedById).Distinct().ToList(), cancellationToken);
            detail.Submissions = submissions.OrderBy(x => x.VersionNo).Select(x => new SubmissionSummaryDto
            {
                Id = x.Id,
                Kind = "Đề cương",
                VersionNo = x.VersionNo,
                SubmittedBy = submitters.GetValueOrDefault(x.SubmittedById, "Tài khoản đã xóa"),
                SubmittedAt = DateTime.SpecifyKind(x.CreatedAt, DateTimeKind.Utc),
                Late = x.Late,
                FileName = x.FileName,
                Note = x.Note
            }).ToList();
        }
        return TopicResult<TopicDetailDto>.Ok(detail);
    }

    private async Task<Backend.Application.Councils.TopicDefenseDto> DefenseOf(DefenseSlot slot, DefenseCouncil council, CancellationToken cancellationToken)
    {
        var corrections = await topics.ListDefenseCorrectionsAsync(council.Id, cancellationToken);
        var names = await topics.GetUserNamesAsync(corrections.Where(c => c.ActorUserId is not null).Select(c => c.ActorUserId!.Value).Distinct().ToList(), cancellationToken);
        var day = RoundRules.FormatDate(council.DefenseDate);
        return new Backend.Application.Councils.TopicDefenseDto
        {
            CouncilId = council.Id,
            Council = council.Name,
            CouncilPublished = slot.PublishedAt is not null,
            Chair = council.Chair?.FullName ?? string.Empty,
            Secretary = council.Secretary?.FullName ?? string.Empty,
            Date = day,
            Start = day.Length > 0 && slot.StartTime is { } start ? $"{day}T{Backend.Application.Councils.CouncilRules.FormatTime(start)}:00" : null,
            End = day.Length > 0 && slot.EndTime is { } end ? $"{day}T{Backend.Application.Councils.CouncilRules.FormatTime(end)}:00" : null,
            Room = council.Room ?? string.Empty,
            Order = slot.Order,
            Corrections = corrections.Select(c => new Backend.Application.Councils.CouncilCorrectionDto
            {
                At = DateTime.SpecifyKind(c.CreatedAt, DateTimeKind.Utc),
                By = c.ActorUserId is { } actor ? names.GetValueOrDefault(actor, "Tài khoản đã xóa") : "Hệ thống",
                Content = c.Detail ?? string.Empty,
                Reason = c.Reason
            }).ToList()
        };
    }
}
