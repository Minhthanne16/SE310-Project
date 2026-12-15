using System.Globalization;
using Backend.Application.Reviewers;
using Backend.Application.Topics;
using Backend.Domain.Entities;

namespace Backend.Application.Councils;

// Một lượt trong bản kế hoạch hội đồng đã đọc từ dữ liệu vào (theo thứ tự bảo vệ); giờ được phép trống ở Nháp (PDR-085).
public sealed record PlannedSlot(Guid TopicId, TimeOnly? Start, TimeOnly? End);

// Hội đồng như Giáo vụ muốn lưu: dùng chung cho kiểm tra trước, tạo, sửa và công bố. Ngày và phòng được phép trống ở Nháp.
public sealed record CouncilPlan(
    Guid? CouncilId,
    Guid RoundId,
    string Name,
    Guid ChairId,
    Guid SecretaryId,
    DateOnly? Date,
    string? Room,
    IReadOnlyList<PlannedSlot> Slots);

// Dữ liệu cần để kiểm tra một kế hoạch, nạp sẵn (không truy cập dữ liệu trong CouncilRules).
public sealed class CouncilCheckContext
{
    public required ThesisRound Round { get; init; }
    public required DateOnly Today { get; init; }
    // Mọi đề tài của đợt theo id.
    public required IReadOnlyDictionary<Guid, ThesisTopic> Topics { get; init; }
    public required IReadOnlyDictionary<Guid, User> Users { get; init; }
    // Hội đồng chưa hủy của đợt (để chặn trùng tên).
    public required IReadOnlyList<DefenseCouncil> RoundCouncils { get; init; }
    // Hội đồng chưa hủy của mọi đợt có cùng ngày bảo vệ, chỉ với lượt có hiệu lực.
    public required IReadOnlyList<DefenseCouncil> SameDayCouncils { get; init; }
    public required IReadOnlyDictionary<Guid, string> RoundNames { get; init; }
}

// Quy tắc hội đồng và lịch bảo vệ (P06): ROLES, BUSINESS_RULES, PDR-014–020, PDR-063. Hàm thuần.
public static class CouncilRules
{
    public const int MaxNameLength = 100;
    public const int MaxRoomLength = 50;
    public const int MaxReasonLength = 800;
    public const int MaxCorrectionLength = 2000;
    public const int MaxSlots = 30;

    public const string NotFoundMessage = "Không tìm thấy hội đồng.";
    public const string RoundNotRunningMessage = "Đợt không còn diễn ra nên không lập hoặc sửa hội đồng.";
    public const string SameMemberMessage = "Chủ tịch và Thư ký phải là hai giảng viên khác nhau.";
    public const string ChangedMessage = "Hội đồng vừa được người khác sửa. Tải lại rồi thử lại.";
    public const string CancelledMessage = "Lịch của hội đồng đã hủy nên không sửa được.";
    public const string ScoredMessage =
        "Hội đồng đã có phiếu điểm: không sửa giờ, phòng hay thành viên, không hủy lịch. Ghi đính chính nếu thông tin lịch sai (PDR-018/020).";
    public const string ReasonRequiredMessage = "Nhập lý do sửa lịch đã công bố.";
    public const string PublishedNoDeleteMessage = "Hội đồng đã công bố không xóa được để lưu vết; dùng Hủy lịch nếu buổi bảo vệ không diễn ra.";
    public const string CancelledNoDeleteMessage = "Hội đồng đã hủy được giữ lại để lưu vết, không xóa được.";
    public const string NoSlotsMessage = "Hội đồng chưa có đề tài nào.";
    public const string NotPublishedMessage = "Chỉ hủy được lịch đã công bố; hội đồng Nháp thì xóa.";
    public const string CorrectionBeforeScoreMessage = "Chưa có phiếu điểm: sửa lịch trực tiếp (kèm lý do) thay vì ghi đính chính.";
    public const string CorrectionNotPublishedMessage = "Chỉ ghi đính chính cho lịch đã công bố.";
    public const string TopicTakenMessage = "Có đề tài vừa được xếp vào hội đồng khác. Tải lại rồi thử lại.";
    public const string AlreadyPublishedMessage = "Lịch đã công bố trước đó; không gửi lại thông báo.";
    public const string NoDraftsMessage = "Không có hội đồng Nháp nào để công bố.";
    public const string DuplicateNameMessage = "Tên hội đồng đã có trong đợt. Đặt tên khác.";

    private static readonly Dictionary<CouncilStatus, string> StatusLabels = new()
    {
        [CouncilStatus.Draft] = "Nháp",
        [CouncilStatus.Published] = "Đã công bố",
        [CouncilStatus.Cancelled] = "Đã hủy"
    };

    public static string Label(CouncilStatus status) => StatusLabels[status];

    public static string SlotLabel(DefenseSlotStatus status) => status switch
    {
        DefenseSlotStatus.Active => "active",
        DefenseSlotStatus.Removed => "removed",
        _ => "cancelled"
    };

    // Giờ dạng HH:mm, 00:00–23:59.
    public static bool TryParseTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    public static string FormatTime(TimeOnly? time) => time is { } value ? value.ToString("HH:mm", CultureInfo.InvariantCulture) : string.Empty;
    public static string FormatDay(DateOnly? date) => date is { } value ? value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "chưa chọn ngày";

    // PDR-017: hai khoảng chỉ chạm nhau ở đầu/cuối không chồng lấn.
    public static bool Overlaps(TimeOnly startA, TimeOnly endA, TimeOnly startB, TimeOnly endB) => startA < endB && startB < endA;

    // Lý do đề tài chưa xếp được vào hội đồng; null = đủ điều kiện. Cùng điều kiện phân công phản biện (PDR-021, PDR-063):
    // có nhóm, chưa kết thúc, đề cương đã được GVHD duyệt. Không yêu cầu đã có GVPB hay báo cáo cuối kỳ.
    public static string? TopicBlocker(ThesisTopic topic, ThesisRound round, DateOnly today)
    {
        var status = TopicRules.Effective(topic, round, today);
        if (status is TopicStatus.Completed or TopicStatus.Ineligible) return ReviewerRules.EndedMessage;
        if (topic.GroupId is null || status is TopicStatus.NotRegistered or TopicStatus.NoGroup or TopicStatus.PendingApproval
            or TopicStatus.Rejected or TopicStatus.Cancelled) return ReviewerRules.NoGroupMessage;
        if (topic.OutlineApprovedAt is null) return ReviewerRules.OutlineNotApprovedMessage;
        return null;
    }

    public const string NoDefenseScheduleMessage = "Chưa cấu hình mốc Lịch bảo vệ nên chưa công bố được.";
    public const string MissingScheduleDateMessage = "Chưa chọn ngày bảo vệ.";
    public const string MissingScheduleRoomMessage = "Chưa nhập phòng bảo vệ.";
    public const string MissingSlotTimesMessage = "Chưa xếp đủ giờ bắt đầu và kết thúc cho các lượt bảo vệ.";
    public const string MissingFinalReportMessage = "Nhóm chưa nộp báo cáo cuối kỳ hợp lệ.";
    public const string DraftDeleteReasonRequiredMessage = "Nhập lý do xóa hội đồng Nháp đã có thành viên, đề tài và lịch.";

    public static string DefenseDateOutOfRangeMessage(DateOnly date, DateOnly minDate, DateOnly maxDate) =>
        $"Ngày bảo vệ {FormatDay(date)} phải nằm trong mốc Lịch bảo vệ ({FormatDay(minDate)}–{FormatDay(maxDate)}).";

    public static string DeleteAfterMilestoneStartMessage(DateOnly startDate) =>
        $"Không thể xóa hội đồng Nháp từ ngày bắt đầu mốc Lịch bảo vệ ({FormatDay(startDate)}).";

    public static string? DeleteDraftBlocker(DefenseCouncil council, RoundMilestone? defenseSchedule, DateOnly todayVietnam)
    {
        if (council.Status == CouncilStatus.Cancelled) return CancelledNoDeleteMessage;
        if (council.Status != CouncilStatus.Draft) return PublishedNoDeleteMessage;
        if (defenseSchedule?.StartDate is { } start && todayVietnam >= start) return DeleteAfterMilestoneStartMessage(start);
        return null;
    }

    // PDR-085 (B07): bắt buộc lý do xóa Nháp khi đã có đủ thành viên, đề tài và lịch.
    public static bool RequiresDeleteReason(DefenseCouncil council)
    {
        var activeSlots = council.Slots.Where(s => s.Status == DefenseSlotStatus.Active).ToList();
        var hasMembers = council.ChairId != Guid.Empty && council.SecretaryId != Guid.Empty;
        var hasTopics = activeSlots.Count > 0;
        var hasSchedule = council.DefenseDate is not null
            && !string.IsNullOrWhiteSpace(council.Room)
            && activeSlots.All(s => s.StartTime is not null && s.EndTime is not null);
        return hasMembers && hasTopics && hasSchedule;
    }

    public sealed record SlotPublishEvaluation(List<string> Reasons, bool MissingFinalReport);

    public static List<string> MissingScheduleReasons(DateOnly? date, string? room, IEnumerable<(Guid TopicId, TimeOnly? Start, TimeOnly? End)> slots,
        IReadOnlyDictionary<Guid, ThesisTopic> topics)
    {
        var reasons = new List<string>();
        if (date is null) reasons.Add(MissingScheduleDateMessage);
        if (string.IsNullOrWhiteSpace(room)) reasons.Add(MissingScheduleRoomMessage);
        var untimed = slots.Where(s => s.Start is null || s.End is null).ToList();
        if (untimed.Count > 0)
        {
            var codes = string.Join(", ", untimed.Select(s => topics.TryGetValue(s.TopicId, out var t) ? t.Code : "?"));
            reasons.Add($"Chưa xếp giờ bảo vệ cho {codes}.");
        }
        return reasons;
    }

    // Đề tài hiện trong kho xếp hội đồng: bỏ đề xuất chưa nhận/bị từ chối/đã hủy.
    public static bool Listed(ThesisTopic topic) => TopicRules.CountsTowardLoad(topic);

    // Kiểm tra mọi bất biến của kế hoạch; danh sách rỗng = lưu được. Không xét trạng thái/phiên bản hội đồng.
    public static List<string> Check(CouncilPlan plan, CouncilCheckContext ctx)
    {
        var problems = new List<string>();
        void Add(string message)
        {
            if (!problems.Contains(message)) problems.Add(message);
        }

        if (ctx.Round.Status != RoundStatus.Running) Add(RoundNotRunningMessage);
        CheckCouncilHeader(plan, ctx, Add);
        var members = new[] { plan.ChairId, plan.SecretaryId };

        var seen = new HashSet<Guid>();
        PlannedSlot? previous = null;
        foreach (var slot in plan.Slots)
        {
            if (!ctx.Topics.TryGetValue(slot.TopicId, out var topic))
            {
                Add("Có đề tài không thuộc đợt này.");
                continue;
            }
            if (!seen.Add(slot.TopicId))
            {
                Add($"{topic.Code} xuất hiện hai lần trong hội đồng.");
                continue;
            }
            if (TopicBlocker(topic, ctx.Round, ctx.Today) is { } blocker) Add($"{topic.Code}: {blocker}.");
            // GVHD không ngồi hội đồng chấm đề tài mình hướng dẫn (BUSINESS_RULES, PDR-070). GVPB được phép (OQ-032, PDR-063).
            if (members.Contains(topic.SupervisorId))
                Add($"{topic.Code}: {PersonName(topic.SupervisorId, ctx)} là GVHD, không được làm PB/CT/TK của đề tài này. Xếp đề tài vào hội đồng khác.");
            // PDR-016: một lượt có hiệu lực mỗi đề tài.
            var owner = ctx.RoundCouncils.FirstOrDefault(c => c.Id != plan.CouncilId && c.Status != CouncilStatus.Cancelled
                && c.Slots.Any(s => s.TopicId == slot.TopicId && s.Status == DefenseSlotStatus.Active));
            if (owner is not null) Add($"{topic.Code} đã thuộc {owner.Name}.");

            // PDR-017/085: ở Nháp có thể để trống cả hai giờ; nếu nhập thì giờ kết thúc phải sau giờ bắt đầu và không chồng lấn.
            if ((slot.Start is null) != (slot.End is null))
                Add($"{topic.Code}: nhập đủ giờ bắt đầu và kết thúc, hoặc để trống cả hai.");
            else if (slot.Start is { } start && slot.End is { } end)
            {
                if (end <= start) Add($"{topic.Code}: giờ kết thúc phải sau giờ bắt đầu.");
                else if (previous is { Start: { } prevStart, End: { } prevEnd } && prevEnd > prevStart && start < prevEnd
                    && ctx.Topics.TryGetValue(previous.TopicId, out var previousTopic))
                    Add($"{topic.Code} bắt đầu trước khi {previousTopic.Code} kết thúc.");
                if (end > start) previous = slot;
            }
        }

        // PDR-014/015: trùng phòng hoặc trùng giảng viên với hội đồng khác cùng ngày (kể cả đợt khác) trong khoảng chồng lấn.
        var valid = plan.Slots.Where(s => s.Start is { } st && s.End is { } en && en > st).ToList();
        CheckSameDayConflicts(plan, valid, ctx, Add);
        return problems;
    }

    // Đánh giá điều kiện công bố cho TỪNG lượt chưa công bố (PDR-084, PDR-085).
    public static SlotPublishEvaluation EvaluateSlotPublish(DefenseCouncil council, DefenseSlot slot, RoundMilestone? defenseSchedule,
        bool hasFinalReport, CouncilCheckContext ctx)
    {
        var reasons = new List<string>();
        void Add(string message)
        {
            if (!reasons.Contains(message)) reasons.Add(message);
        }

        var plan = PlanOf(council);
        if (ctx.Round.Status != RoundStatus.Running) Add(RoundNotRunningMessage);
        CheckCouncilHeader(plan, ctx, Add);
        if (defenseSchedule is not { StartDate: { } minDate, EndDate: { } maxDate }) Add(NoDefenseScheduleMessage);
        else if (council.DefenseDate is { } d && (d < minDate || d > maxDate)) Add(DefenseDateOutOfRangeMessage(d, minDate, maxDate));
        if (council.DefenseDate is null) Add(MissingScheduleDateMessage);
        if (string.IsNullOrWhiteSpace(council.Room)) Add(MissingScheduleRoomMessage);

        var code = ctx.Topics.TryGetValue(slot.TopicId, out var topic) ? topic.Code : "?";
        if (slot.StartTime is not { } start || slot.EndTime is not { } end)
        {
            Add($"Chưa xếp giờ bảo vệ cho {code}.");
        }
        else if (end <= start)
        {
            Add($"{code}: giờ kết thúc phải sau giờ bắt đầu.");
        }
        else
        {
            var activeSlots = council.Slots.Where(s => s.Status == DefenseSlotStatus.Active && s.Id != slot.Id)
                .OrderBy(s => s.Order).ToList();
            foreach (var otherSlot in activeSlots)
            {
                if (otherSlot.StartTime is not { } oStart || otherSlot.EndTime is not { } oEnd || oEnd <= oStart) continue;
                if (otherSlot.Order < slot.Order && start < oEnd && ctx.Topics.TryGetValue(otherSlot.TopicId, out var prevTopic))
                    Add($"{code} bắt đầu trước khi {prevTopic.Code} kết thúc.");
                else if (otherSlot.Order > slot.Order && oStart < end && ctx.Topics.TryGetValue(otherSlot.TopicId, out var nextTopic))
                    Add($"{nextTopic.Code} bắt đầu trước khi {code} kết thúc.");
            }
        }

        if (topic is null)
        {
            Add("Có đề tài không thuộc đợt này.");
        }
        else
        {
            var members = new[] { council.ChairId, council.SecretaryId };
            if (council.Slots.Count(s => s.Status == DefenseSlotStatus.Active && s.TopicId == slot.TopicId) > 1)
                Add($"{topic.Code} xuất hiện hai lần trong hội đồng.");
            if (TopicBlocker(topic, ctx.Round, ctx.Today) is { } blocker) Add($"{topic.Code}: {blocker}.");
            if (members.Contains(topic.SupervisorId))
                Add($"{topic.Code}: {PersonName(topic.SupervisorId, ctx)} là GVHD, không được làm PB/CT/TK của đề tài này. Xếp đề tài vào hội đồng khác.");
            var owner = ctx.RoundCouncils.FirstOrDefault(c => c.Id != council.Id && c.Status != CouncilStatus.Cancelled
                && c.Slots.Any(s => s.TopicId == slot.TopicId && s.Status == DefenseSlotStatus.Active));
            if (owner is not null) Add($"{topic.Code} đã thuộc {owner.Name}.");
        }

        if (slot.StartTime is { } sStart && slot.EndTime is { } sEnd && sEnd > sStart)
            CheckSameDayConflicts(plan, [new PlannedSlot(slot.TopicId, sStart, sEnd)], ctx, Add);

        var missingFinal = !hasFinalReport;
        if (missingFinal) Add(MissingFinalReportMessage);
        return new SlotPublishEvaluation(reasons, missingFinal);
    }

    private static void CheckCouncilHeader(CouncilPlan plan, CouncilCheckContext ctx, Action<string> add)
    {
        var normalizedName = NormalizeName(plan.Name);
        if (ctx.RoundCouncils.Any(c => c.Id != plan.CouncilId && c.Status != CouncilStatus.Cancelled && NormalizeName(c.Name) == normalizedName))
            add(DuplicateNameMessage);
        if (plan.ChairId == plan.SecretaryId) add(SameMemberMessage);
        MemberProblem("Chủ tịch", plan.ChairId, ctx, add);
        MemberProblem("Thư ký", plan.SecretaryId, ctx, add);
    }

    private static void CheckSameDayConflicts(CouncilPlan plan, IReadOnlyList<PlannedSlot> valid, CouncilCheckContext ctx, Action<string> add)
    {
        var room = DefenseCouncil.NormalizeRoom(plan.Room);
        var members = new[] { plan.ChairId, plan.SecretaryId };
        if (plan.Date is not { } planDate || valid.Count == 0) return;
        foreach (var other in ctx.SameDayCouncils)
        {
            if (other.Id == plan.CouncilId || other.Status == CouncilStatus.Cancelled || other.DefenseDate != planDate) continue;
            var otherSlots = other.Slots.Where(s => s.Status == DefenseSlotStatus.Active
                && s.StartTime is { } os && s.EndTime is { } oe && oe > os).ToList();
            var overlap = valid.Any(a => otherSlots.Any(b => Overlaps(a.Start!.Value, a.End!.Value, b.StartTime!.Value, b.EndTime!.Value)));
            if (!overlap) continue;
            var label = $"{other.Name}{(other.RoundId == plan.RoundId ? string.Empty : $" · {ctx.RoundNames.GetValueOrDefault(other.RoundId, "đợt khác")}")}";
            var span = $"{FormatTime(otherSlots.Min(s => s.StartTime!.Value))}–{FormatTime(otherSlots.Max(s => s.EndTime!.Value))}";
            if (room is { Length: > 0 } && room == other.NormalizedRoom) add($"Phòng {plan.Room!.Trim()} trùng giờ với {label} ({span}).");
            foreach (var member in members.Distinct())
                if (member == other.ChairId || member == other.SecretaryId)
                    add($"{PersonName(member, ctx)} trùng giờ với {label} ({span}).");
        }
    }

    // Kế hoạch tương ứng với hội đồng đã lưu (để tính xung đột hiện tại và kiểm tra lại khi công bố).
    public static CouncilPlan PlanOf(DefenseCouncil council) => new(council.Id, council.RoundId, council.Name, council.ChairId,
        council.SecretaryId, council.DefenseDate, council.Room,
        council.Slots.Where(s => s.Status == DefenseSlotStatus.Active).OrderBy(s => s.Order)
            .Select(s => new PlannedSlot(s.TopicId, s.StartTime, s.EndTime)).ToList());

    // Mô tả lịch để ghi lịch sử: giữ được thông tin lịch cũ khi sửa (PDR-016/018).
    public static string Describe(CouncilPlan plan, IReadOnlyDictionary<Guid, ThesisTopic> topics, IReadOnlyDictionary<Guid, User> users)
    {
        string Who(Guid id) => users.TryGetValue(id, out var u) ? $"{u.FullName} ({u.UserCode})" : "(không rõ)";
        var slots = plan.Slots.Count == 0 ? "chưa có đề tài"
            : string.Join("; ", plan.Slots.Select((s, i) =>
            {
                var code = topics.TryGetValue(s.TopicId, out var t) ? t.Code : "?";
                var time = s.Start is { } st && s.End is { } en ? $"{FormatTime(st)}–{FormatTime(en)}" : "chưa xếp giờ";
                return $"{i + 1}. {code} {time}";
            }));
        var roomLabel = string.IsNullOrWhiteSpace(plan.Room) ? "chưa chọn phòng" : plan.Room.Trim();
        return $"{plan.Name} · Chủ tịch {Who(plan.ChairId)} · Thư ký {Who(plan.SecretaryId)} · ngày {FormatDay(plan.Date)} · phòng {roomLabel} · lượt: {slots}";
    }

    public static string NormalizeName(string? name) => CleanText(name).ToLowerInvariant();

    public static string CleanText(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static void MemberProblem(string role, Guid id, CouncilCheckContext ctx, Action<string> add)
    {
        if (!ctx.Users.TryGetValue(id, out var user) || user.Role != UserRole.Lecturer || !TopicMapping.IsCommitteeOf(ctx.Round, id))
        {
            add($"{role} không có vai trò Hội đồng trong đợt.");
            return;
        }
        if (!user.IsActive) add($"Tài khoản {role.ToLowerInvariant()} {user.FullName} đang bị vô hiệu hóa.");
    }

    private static string PersonName(Guid id, CouncilCheckContext ctx) =>
        ctx.Users.TryGetValue(id, out var user) ? user.FullName : "Giảng viên";
}
