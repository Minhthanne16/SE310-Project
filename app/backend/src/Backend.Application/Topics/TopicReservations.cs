using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Topics;

// Giữ chỗ khi Giảng viên gửi đề tài kèm Sinh viên (PDR-068; PDR-079 P9). Lời mời chờ Sinh viên xác nhận trong
// thời gian đăng ký; hết hạn cuối ngày kết thúc mốc đăng ký (tính lười, tác vụ nền ở P9c ghi lại trạng thái).
public sealed class TopicReservationDto
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    // Pending | Confirmed | Declined | Expired | Cancelled | Superseded (Pending quá hạn trả Expired).
    public string Status { get; set; } = string.Empty;
}

// Lời mời của chính Sinh viên (màn xác nhận).
public sealed class MyReservationDto
{
    public Guid Id { get; set; }
    public Guid TopicId { get; set; }
    public string TopicCode { get; set; } = string.Empty;
    public string TopicTitle { get; set; } = string.Empty;
    public string Supervisor { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    // yyyy-MM-dd: hạn xác nhận (ngày kết thúc mốc đăng ký); null khi chưa đặt.
    public string? Deadline { get; set; }
    public bool CanRespond { get; set; }
}

public sealed record ListMyReservationsQuery(Guid StudentId, Guid RoundId) : IRequest<TopicResult<List<MyReservationDto>>>;
public sealed record ConfirmReservationCommand(Guid StudentId, Guid ReservationId) : IRequest<TopicResult<List<MyReservationDto>>>;
public sealed record DeclineReservationCommand(Guid StudentId, Guid ReservationId) : IRequest<TopicResult<List<MyReservationDto>>>;

public static class ReservationRules
{
    public const string Invite = "Mời giữ chỗ";
    public const string Cancel = "Hủy giữ chỗ";
    public const string Confirm = "Xác nhận giữ chỗ";
    public const string Decline = "Từ chối giữ chỗ";
    public const string Expire = "Giữ chỗ hết hạn";
    public const string NotFoundMessage = "Không tìm thấy lời mời giữ chỗ.";

    // Hết hạn: qua ngày kết thúc mốc "Công bố đề tài · SV đăng ký" (giờ Việt Nam). Mốc chưa có ngày kết thúc thì không hết hạn.
    public static bool Expired(ThesisRound round, DateOnly today) =>
        TopicRules.MilestoneEnd(round, MilestoneKey.TopicRegistration) is { } end && today > end;

    // Trạng thái suy ra khi đọc, không sửa dữ liệu gốc. Dữ liệu cũ còn Confirmed mà nhóm không còn thành viên
    // thì hiển thị như đã hủy (Cancelled), cùng trạng thái mà hủy ghi danh hiện ghi.
    public static ReservationStatus Effective(TopicReservation r, ThesisRound round, DateOnly today, bool hasGroup = true) =>
        r.Status == ReservationStatus.Pending && Expired(round, today) ? ReservationStatus.Expired
        : r.Status == ReservationStatus.Confirmed && !hasGroup ? ReservationStatus.Cancelled
        : r.Status;

    public static bool ActivePending(TopicReservation r, ThesisRound round, DateOnly today) =>
        Effective(r, round, today) == ReservationStatus.Pending;

    // Xác nhận từ dữ liệu cũ chỉ giữ chỗ nếu đề tài vẫn có nhóm.
    public static bool HoldsTopic(IEnumerable<TopicReservation> reservations, bool hasGroup, ThesisRound round, DateOnly today) =>
        reservations.Any(r => ActivePending(r, round, today) || (hasGroup && r.Status == ReservationStatus.Confirmed));

    // Số chỗ (PDR-068 mục 5): đã có trong nhóm + đang giữ chỗ chờ xác nhận; còn trống = tối đa − hai số đó.
    public static (int Reserved, int Open) Seats(ThesisRound round, int members, IEnumerable<TopicReservation> reservations, DateOnly today)
    {
        var pending = reservations.Count(r => ActivePending(r, round, today));
        var maxGroupSize = RoundRules.EffectiveMaxGroupSize(round.MaxGroupSize);
        return (pending, Math.Max(0, maxGroupSize - members - pending));
    }

    public static string Label(ReservationStatus status) => status.ToString();
}

// Lập kế hoạch giữ chỗ khi Giảng viên tạo/sửa đề tài: kiểm tra, lời mời thêm/hủy, cảnh báo.
internal sealed record ReservationPlan(
    TopicResultStatus? FailStatus, string? FailMessage,
    List<Guid> Add, List<TopicReservation> Cancel, List<string> Warnings)
{
    public bool Changed => Add.Count > 0 || Cancel.Count > 0;
    public static ReservationPlan Fail(TopicResultStatus status, string message) => new(status, message, [], [], []);
}

internal static class ReservationPlanner
{
    public static async Task<ReservationPlan> PlanAsync(ThesisRound round, ThesisTopic? topic, IReadOnlyList<Guid> requested,
        DateOnly today, ITopicRepository topics, IGroupRepository groups, CancellationToken ct)
    {
        if (requested.Distinct().Count() != requested.Count)
            return ReservationPlan.Fail(TopicResultStatus.Invalid, "Danh sách sinh viên giữ chỗ bị trùng.");
        if (requested.FirstOrDefault(id => !TopicMapping.IsStudentOf(round, id)) is var outsider && outsider != Guid.Empty)
            return ReservationPlan.Fail(TopicResultStatus.Invalid, "Có sinh viên không thuộc đợt này.");

        var existing = topic is null ? [] : await topics.ListReservationsAsync([topic.Id], ct);
        var pending = existing.Where(r => ReservationRules.ActivePending(r, round, today)).ToList();
        var confirmed = existing.Where(r => r.Status == ReservationStatus.Confirmed).Select(r => r.StudentId).ToHashSet();
        if (confirmed.Any(id => !requested.Contains(id)))
            return ReservationPlan.Fail(TopicResultStatus.Conflict, "Không gỡ được sinh viên đã xác nhận giữ chỗ.");

        var add = requested.Where(id => !confirmed.Contains(id) && pending.All(p => p.StudentId != id)).ToList();
        var cancel = pending.Where(p => !requested.Contains(p.StudentId)).ToList();
        if ((add.Count > 0 || cancel.Count > 0) && TopicRules.SubmitBlocker(round, today) is { } blocker)
            return ReservationPlan.Fail(TopicResultStatus.Conflict, blocker);

        var members = topic?.GroupId is { } g ? (await groups.GetGroupsAsync([g], ct)).GetValueOrDefault(g)?.Members.Count ?? 0 : 0;
        var keptPending = pending.Count - cancel.Count;
        var maxGroupSize = RoundRules.EffectiveMaxGroupSize(round.MaxGroupSize);
        if (members + keptPending + add.Count > maxGroupSize)
            return ReservationPlan.Fail(TopicResultStatus.Invalid,
                $"Mỗi nhóm có tối đa {maxGroupSize} sinh viên (tính cả sinh viên đã vào nhóm và đang giữ chỗ).");

        var warnings = new List<string>();
        if (add.Count > 0)
        {
            // PDR-068: đã có nhóm/ghi danh/đề xuất đang hoạt động thì không mời được (đề xuất cũng tạo nhóm).
            var grouped = await groups.GetGroupedStudentIdsAsync(round.Id, add, ct);
            if (grouped.Count > 0)
            {
                var names = await topics.GetUserNamesAsync(grouped.ToList(), ct);
                return ReservationPlan.Fail(TopicResultStatus.Conflict,
                    $"Sinh viên {string.Join(", ", grouped.Select(id => names.GetValueOrDefault(id, id.ToString())))} đã có nhóm trong đợt.");
            }
            // PDR-079: đang được giữ chỗ ở đề tài khác vẫn mời được, chỉ cảnh báo.
            var elsewhere = (await topics.ListStudentReservationsAsync(round.Id, add, ct))
                .Where(r => r.TopicId != topic?.Id && ReservationRules.ActivePending(r, round, today))
                .Select(r => r.StudentId).Distinct().ToList();
            if (elsewhere.Count > 0)
            {
                var names = await topics.GetUserNamesAsync(elsewhere, ct);
                warnings.AddRange(elsewhere.Select(id =>
                    $"{names.GetValueOrDefault(id, "Sinh viên")} đang được giữ chỗ ở đề tài khác; ai được xác nhận trước thì giữ chỗ."));
            }
        }
        return new ReservationPlan(null, null, add, cancel, warnings);
    }

    public const string CapacityChangedMessage = "Số chỗ của đề tài vừa thay đổi do yêu cầu khác. Tải lại rồi thử lại.";

    // false = thua tranh chấp về sức chứa nên không lưu lời mời nào (QA-09).
    public static async Task<bool> ApplyAsync(ReservationPlan plan, ThesisRound round, ThesisTopic topic, Guid lecturerId, DateTime now,
        DateOnly today, ITopicRepository topics, CancellationToken ct)
    {
        if (!plan.Changed) return true;
        var names = await topics.GetUserNamesAsync(plan.Add.Concat(plan.Cancel.Select(c => c.StudentId)).Append(lecturerId).Distinct().ToList(), ct);
        var lecturer = names.GetValueOrDefault(lecturerId, "Giảng viên");
        var history = new List<TopicHistoryEntry>();
        if (plan.Add.Count > 0)
            history.Add(TopicMapping.History(topic, lecturerId, TopicHistoryCategories.Group, ReservationRules.Invite, now,
                string.Join(", ", plan.Add.Select(id => names.GetValueOrDefault(id, "")))));
        if (plan.Cancel.Count > 0)
            history.Add(TopicMapping.History(topic, lecturerId, TopicHistoryCategories.Group, ReservationRules.Cancel, now,
                string.Join(", ", plan.Cancel.Select(c => names.GetValueOrDefault(c.StudentId, "")))));
        var batch = Guid.NewGuid();
        var notifications = plan.Add.Select(id => new Notification
        {
            BatchId = batch, RecipientUserId = id, SenderUserId = lecturerId, Kind = NotificationKinds.Reservation, CreatedAt = now,
            Text = $"{lecturer} mời bạn giữ chỗ ở đề tài “{topic.Title}”. Xác nhận hoặc từ chối trong thời gian đăng ký.",
            Href = RoundMapping.StudentRoundHref(round.Id, "de-tai")
        }).Concat(plan.Cancel.Select(c => new Notification
        {
            BatchId = batch, RecipientUserId = c.StudentId, SenderUserId = lecturerId, Kind = NotificationKinds.Reservation, CreatedAt = now,
            Text = $"{lecturer} đã hủy lời mời giữ chỗ ở đề tài “{topic.Title}”.", Href = RoundMapping.StudentRoundHref(round.Id, "de-tai")
        })).ToList();
        var added = plan.Add.Select(id => new TopicReservation
        {
            TopicId = topic.Id, RoundId = round.Id, StudentId = id, CreatedById = lecturerId, CreatedAt = now
        }).ToList();
        return await topics.SaveReservationChangesAsync(topic.Id, RoundRules.EffectiveMaxGroupSize(round.MaxGroupSize), ReservationRules.Expired(round, today), added,
            plan.Cancel.Select(c => c.Id).ToList(), now, history, notifications, ct);
    }

    // Danh sách giữ chỗ và số chỗ cho DTO đề tài.
    public static async Task FillAsync(IReadOnlyCollection<TopicDto> dtos, ThesisRound round, DateOnly today, bool withNames,
        ITopicRepository topics, CancellationToken ct, IReadOnlyDictionary<Guid, int>? memberCounts = null)
    {
        if (dtos.Count == 0) return;
        var all = (await topics.ListReservationsAsync(dtos.Select(d => d.Id).ToList(), ct)).ToLookup(r => r.TopicId);
        var names = withNames
            ? await topics.GetUserNamesAsync(all.SelectMany(g => g).Select(r => r.StudentId).Distinct().ToList(), ct)
            : new Dictionary<Guid, string>();
        var codes = withNames
            ? round.Participants.Where(p => p.User is not null).ToDictionary(p => p.UserId, p => p.User!.UserCode)
            : new Dictionary<Guid, string>();
        foreach (var dto in dtos)
        {
            var list = all[dto.Id].ToList();
            var members = memberCounts?.GetValueOrDefault(dto.Id) ?? dto.Group.Count;
            (dto.ReservedCount, dto.OpenSeats) = ReservationRules.Seats(round, members, list, today);
            dto.Reserved = ReservationRules.HoldsTopic(list, members > 0, round, today);
            if (withNames)
                dto.Reservations = list
                    .Where(r => r.Status is ReservationStatus.Pending or ReservationStatus.Confirmed)
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => new TopicReservationDto
                    {
                        Id = r.Id, StudentId = r.StudentId, Code = codes.GetValueOrDefault(r.StudentId, string.Empty),
                        Name = names.GetValueOrDefault(r.StudentId, string.Empty),
                        Status = ReservationRules.Label(ReservationRules.Effective(r, round, today, members > 0))
                    }).ToList();
        }
    }
}

public sealed class TopicReservationHandler(
    IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups, TimeProvider clock) :
    IRequestHandler<ListMyReservationsQuery, TopicResult<List<MyReservationDto>>>,
    IRequestHandler<ConfirmReservationCommand, TopicResult<List<MyReservationDto>>>,
    IRequestHandler<DeclineReservationCommand, TopicResult<List<MyReservationDto>>>
{
    public async Task<TopicResult<List<MyReservationDto>>> Handle(ListMyReservationsQuery request, CancellationToken ct)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null || !TopicMapping.IsStudentOf(round, request.StudentId) || round.Status == RoundStatus.Draft)
            return Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        return TopicResult<List<MyReservationDto>>.Ok(await Mine(round, request.StudentId, ct));
    }

    public async Task<TopicResult<List<MyReservationDto>>> Handle(ConfirmReservationCommand request, CancellationToken ct)
    {
        var (reservation, round, topic, fail) = await Load(request.StudentId, request.ReservationId, ct);
        if (fail is not null) return fail;
        var today = RoundRules.TodayVietnam(clock);
        if (reservation!.Status == ReservationStatus.Confirmed)
            return await AlreadyConfirmed(round!, topic!, request.StudentId, ct);
        if (ReservationRules.Effective(reservation, round!, today) != ReservationStatus.Pending)
            return Fail(TopicResultStatus.Conflict, "Lời mời không còn chờ xác nhận.");
        if (!TopicRules.RegistrationOpen(round!, today))
            return Fail(TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage);
        if (await groups.GetByStudentAsync(round!.Id, request.StudentId, ct) is not null)
            return Fail(TopicResultStatus.Conflict, "Bạn đã có nhóm trong đợt nên không xác nhận được giữ chỗ.");

        var now = clock.GetUtcNow().UtcDateTime;
        var names = await topics.GetUserNamesAsync([request.StudentId], ct);
        var me = names.GetValueOrDefault(request.StudentId, "Sinh viên");
        var history = TopicMapping.History(topic!, request.StudentId, TopicHistoryCategories.Group, ReservationRules.Confirm, now, me);
        var notifications = new List<Notification>
        {
            new()
            {
                BatchId = Guid.NewGuid(), RecipientUserId = topic!.SupervisorId, SenderUserId = request.StudentId,
                Kind = NotificationKinds.Reservation, CreatedAt = now,
                Text = $"{me} đã xác nhận giữ chỗ ở đề tài {topic.Code} “{topic.Title}”.",
                Href = RoundMapping.LecturerRoundHref(round.Id)
            }
        };
        var outcome = await groups.ConfirmReservationAsync(reservation, RoundRules.EffectiveMaxGroupSize(round.MaxGroupSize), now, history, notifications,
            () => !TopicRules.RegistrationOpen(round, RoundRules.TodayVietnam(clock)), ct);
        return outcome switch
        {
            ReservationConfirmOutcome.Confirmed => TopicResult<List<MyReservationDto>>.Ok(await Mine(round, request.StudentId, ct),
                "Đã xác nhận giữ chỗ. Bạn đã vào nhóm của đề tài."),
            ReservationConfirmOutcome.NotPending => (await topics.GetReservationAsync(reservation.Id, ct))?.Status == ReservationStatus.Confirmed
                ? await AlreadyConfirmed(round, topic, request.StudentId, ct)
                : Fail(TopicResultStatus.Conflict, "Lời mời không còn chờ xác nhận."),
            ReservationConfirmOutcome.RegistrationClosed => Fail(TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage),
            ReservationConfirmOutcome.StudentHasGroup => Fail(TopicResultStatus.Conflict, "Bạn đã có nhóm trong đợt nên không xác nhận được giữ chỗ."),
            _ => Fail(TopicResultStatus.Conflict, "Nhóm của đề tài đã đủ sinh viên.")
        };
    }

    // Xác nhận lặp chỉ thành công giả khi sinh viên vẫn ở nhóm đang giữ đề tài này; đã hủy ghi danh thì lịch sử xác nhận
    // còn nhưng không còn chỗ (QA-14, PDR-047).
    private async Task<TopicResult<List<MyReservationDto>>> AlreadyConfirmed(ThesisRound round, ThesisTopic topic, Guid studentId, CancellationToken ct)
    {
        var current = await topics.GetByIdAsync(topic.Id, ct);
        var group = await groups.GetByStudentAsync(round.Id, studentId, ct);
        if (current?.GroupId is null || group is null || current.GroupId != group.Id)
            return Fail(TopicResultStatus.Conflict, "Nhóm đã hủy ghi danh đề tài này nên giữ chỗ không còn hiệu lực. Ghi danh lại ở trang đề tài nếu còn thời gian đăng ký.");
        return TopicResult<List<MyReservationDto>>.Ok(await Mine(round, studentId, ct), "Bạn đã xác nhận giữ chỗ này.");
    }

    public async Task<TopicResult<List<MyReservationDto>>> Handle(DeclineReservationCommand request, CancellationToken ct)
    {
        var (reservation, round, topic, fail) = await Load(request.StudentId, request.ReservationId, ct);
        if (fail is not null) return fail;
        if (reservation!.Status == ReservationStatus.Declined)
            return TopicResult<List<MyReservationDto>>.Ok(await Mine(round!, request.StudentId, ct), "Bạn đã từ chối giữ chỗ này.");
        var today = RoundRules.TodayVietnam(clock);
        if (ReservationRules.Effective(reservation, round!, today) != ReservationStatus.Pending)
            return Fail(TopicResultStatus.Conflict, "Lời mời không còn chờ xác nhận.");
        var now = clock.GetUtcNow().UtcDateTime;
        var names = await topics.GetUserNamesAsync([request.StudentId], ct);
        var me = names.GetValueOrDefault(request.StudentId, "Sinh viên");
        var history = TopicMapping.History(topic!, request.StudentId, TopicHistoryCategories.Group, ReservationRules.Decline, now, me);
        var notice = new Notification
        {
            BatchId = Guid.NewGuid(), RecipientUserId = topic!.SupervisorId, SenderUserId = request.StudentId,
            Kind = NotificationKinds.Reservation, CreatedAt = now,
            Text = $"{me} đã từ chối giữ chỗ ở đề tài {topic.Code} “{topic.Title}”; chỗ đã trả lại.",
            Href = RoundMapping.LecturerRoundHref(round!.Id)
        };
        if (!await topics.CloseReservationAsync(reservation.Id, reservation.RoundId, ReservationStatus.Declined, now, [history], [notice],
                () => RoundRules.TodayVietnam(clock), ct)
            && (await topics.GetReservationAsync(reservation.Id, ct))?.Status != ReservationStatus.Declined)
            return Fail(TopicResultStatus.Conflict, "Lời mời không còn chờ xác nhận.");
        return TopicResult<List<MyReservationDto>>.Ok(await Mine(round, request.StudentId, ct), "Đã từ chối giữ chỗ; chỗ đã trả lại.");
    }

    // Chỉ chính sinh viên được mời; người khác trả như không tồn tại.
    private async Task<(TopicReservation?, ThesisRound?, ThesisTopic?, TopicResult<List<MyReservationDto>>?)> Load(
        Guid studentId, Guid id, CancellationToken ct)
    {
        var reservation = await topics.GetReservationAsync(id, ct);
        if (reservation is null || reservation.StudentId != studentId)
            return (null, null, null, Fail(TopicResultStatus.NotFound, ReservationRules.NotFoundMessage));
        var round = (await rounds.GetByIdAsync(reservation.RoundId, ct))!;
        var topic = await topics.GetByIdAsync(reservation.TopicId, ct);
        // Sinh viên chỉ thấy lời mời sau khi công bố danh sách đề tài.
        if (topic is null || round.TopicsPublishedAt is null)
            return (null, null, null, Fail(TopicResultStatus.NotFound, ReservationRules.NotFoundMessage));
        return (reservation, round, topic, null);
    }

    private async Task<List<MyReservationDto>> Mine(ThesisRound round, Guid studentId, CancellationToken ct)
    {
        if (round.TopicsPublishedAt is null) return [];
        var today = RoundRules.TodayVietnam(clock);
        var list = await topics.ListStudentReservationsAsync(round.Id, [studentId], ct);
        var roundTopics = (await topics.ListByRoundAsync(round.Id, cancellationToken: ct)).ToDictionary(t => t.Id);
        var groupIds = roundTopics.Values.Where(t => t.GroupId is not null).Select(t => t.GroupId!.Value).Distinct().ToList();
        var memberships = groupIds.Count == 0 ? new Dictionary<Guid, ThesisGroup>() : await groups.GetGroupsAsync(groupIds, ct);
        var open = TopicRules.RegistrationOpen(round, today);
        var deadline = TopicRules.MilestoneEnd(round, MilestoneKey.TopicRegistration) is { } end ? RoundRules.FormatDate(end) : null;
        return list.Where(r => roundTopics.ContainsKey(r.TopicId)).OrderByDescending(r => r.CreatedAt).Select(r =>
        {
            var t = roundTopics[r.TopicId];
            var hasGroup = t.GroupId is { } g && memberships.GetValueOrDefault(g)?.Members.Count > 0;
            var status = ReservationRules.Effective(r, round, today, hasGroup);
            return new MyReservationDto
            {
                Id = r.Id, TopicId = t.Id, TopicCode = t.Code, TopicTitle = t.Title,
                Supervisor = t.Supervisor?.FullName ?? string.Empty, Status = ReservationRules.Label(status),
                CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc), Deadline = deadline,
                CanRespond = open && status == ReservationStatus.Pending
            };
        }).ToList();
    }

    private static TopicResult<List<MyReservationDto>> Fail(TopicResultStatus status, string message) =>
        TopicResult<List<MyReservationDto>>.Fail(status, message);
}

// Tác vụ nền P9c: ghi Expired cho lời mời quá hạn (cuối ngày kết thúc mốc đăng ký), ghi lịch sử tác nhân "Hệ thống"
// và báo Giảng viên. Cập nhật có điều kiện Status = Pending nên chạy lặp/song song không nhân đôi thông báo.
public sealed record ExpireReservationsCommand : IRequest<int>;

// PDR-064: hết hạn đăng ký thì lưu trạng thái thật vào CSDL (không chỉ suy ra khi đọc), kèm lịch sử tác nhân Hệ thống.
public sealed record CloseRegistrationsCommand : IRequest<int>;

public sealed class CloseRegistrationsHandler(IRoundRepository rounds, ITopicRepository topics, TimeProvider clock)
    : IRequestHandler<CloseRegistrationsCommand, int>
{
    public const string Reason = "Hết hạn đăng ký đề tài";

    public async Task<int> Handle(CloseRegistrationsCommand request, CancellationToken ct)
    {
        var today = RoundRules.TodayVietnam(clock);
        var due = (await rounds.ListAsync(RoundStatus.Running, program: null, normalizedSearch: null, ct))
            .Where(r => TopicRules.RegistrationClosed(r, today)).ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        var count = 0;
        foreach (var round in due)
            count += await topics.CloseRegistrationAsync(round.Id, now, today, (id, from, to) => new TopicHistoryEntry
            {
                TopicId = id, ActorUserId = null, Category = TopicHistoryCategories.Status, CreatedAt = now,
                Action = to == TopicStatus.Cancelled ? "Hủy đề xuất" : "Hết hạn đăng ký",
                Detail = $"{TopicRules.Label(from)} → {TopicRules.Label(to)}; lý do: {Reason}"
            }, ct);
        return count;
    }
}

public sealed class ExpireReservationsHandler(IRoundRepository rounds, ITopicRepository topics, TimeProvider clock)
    : IRequestHandler<ExpireReservationsCommand, int>
{
    public async Task<int> Handle(ExpireReservationsCommand request, CancellationToken ct)
    {
        var today = RoundRules.TodayVietnam(clock);
        var due = (await rounds.ListAsync(status: null, program: null, normalizedSearch: null, ct))
            .Where(r => ReservationRules.Expired(r, today)).ToDictionary(r => r.Id);
        if (due.Count == 0) return 0;
        var pending = await topics.ListPendingReservationsAsync(due.Keys.ToList(), ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var count = 0;
        foreach (var r in pending)
        {
            var topic = await topics.GetByIdAsync(r.TopicId, ct);
            if (topic is null) continue;
            var name = (await topics.GetUserNamesAsync([r.StudentId], ct)).GetValueOrDefault(r.StudentId, "Sinh viên");
            var history = TopicMapping.History(topic, null, TopicHistoryCategories.Group, ReservationRules.Expire, now, name);
            var notice = new Notification
            {
                BatchId = Guid.NewGuid(), RecipientUserId = topic.SupervisorId, Kind = NotificationKinds.Reservation, CreatedAt = now,
                Text = $"{name} chưa xác nhận giữ chỗ ở đề tài {topic.Code} “{topic.Title}” khi hết thời gian đăng ký; chỗ đã trả lại.",
                Href = RoundMapping.LecturerRoundHref(r.RoundId)
            };
            if (await topics.CloseReservationAsync(r.Id, r.RoundId, ReservationStatus.Expired, now, [history], [notice],
                    () => RoundRules.TodayVietnam(clock), ct)) count++;
        }
        return count;
    }
}
