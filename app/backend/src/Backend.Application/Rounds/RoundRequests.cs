using System.Globalization;
using Backend.Application.Common;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Backend.Application.Rounds;

public enum RoundResultStatus { Ok, Created, NotFound, Conflict, Invalid }

public sealed record RoundResult<T>(RoundResultStatus Status, ApiResponse<T> Response)
{
    public static RoundResult<T> Ok(T data, string message = "Thao tác thành công") =>
        new(RoundResultStatus.Ok, ApiResponse<T>.Ok(data, message));

    public static RoundResult<T> Fail(RoundResultStatus status, string message, List<string>? errors = null) =>
        new(status, ApiResponse<T>.Fail(message, errors));
}

// ViewerId = null: Giáo vụ thấy mọi đợt. Có giá trị: Giảng viên/Sinh viên chỉ thấy đợt đã mở mà mình tham gia.
public record GetRoundsQuery(string? Status, string? Program, string? Search, Guid? ViewerId = null) : IRequest<ApiResponse<IReadOnlyList<RoundDto>>>;
public record GetRoundQuery(Guid Id, Guid? ViewerId = null) : IRequest<RoundResult<RoundDto>>;
public record CreateRoundCommand(RoundInputDto Round) : IRequest<RoundResult<RoundDto>>;
public record UpdateRoundCommand(Guid Id, RoundInfoDto Round, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record UpdateRoundGradingCommand(Guid Id, UpdateRoundGradingDto Input, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record GetProgramDefaultsQuery(string Program) : IRequest<ApiResponse<ProgramRoundDefaultsDto>>;
public record UpdateRoundMilestonesCommand(Guid Id, RoundMilestonesInputDto Input, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record ExtendRegistrationCommand(Guid Id, ExtendRegistrationDto Input, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
// PDR-091: chế độ demo, dời cả lịch của đợt để mốc Key bắt đầu từ hôm nay.
public record JumpToMilestoneCommand(Guid Id, string Key, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record OpenRoundCommand(Guid Id, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record FinishRoundCommand(Guid Id, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
// ActorId: Giáo vụ công bố, ghi vào lịch sử từng đề tài (null = Hệ thống).
public record PublishRoundTopicsCommand(Guid Id, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record DeleteRoundCommand(Guid Id) : IRequest<RoundResult<bool>>;
// Kind là "lecturers" hoặc "students" (đoạn cuối của URL).
public record GetPeopleQuery(string Kind) : IRequest<ApiResponse<IReadOnlyList<ParticipantDto>>>;
public record GetCandidatesQuery(Guid Id, string Kind) : IRequest<RoundResult<IReadOnlyList<CandidateDto>>>;
public record CheckParticipantsCommand(Guid Id, string Kind, IReadOnlyList<string> Codes) : IRequest<RoundResult<IReadOnlyList<ParticipantCheckDto>>>;
public record AddParticipantsCommand(Guid Id, string Kind, IReadOnlyList<string> Codes, Guid? ActorId = null, bool? IsSupervisor = null, bool? IsReviewer = null, bool? IsCommittee = null) : IRequest<RoundResult<AddParticipantsResultDto>>;
public record RemoveParticipantCommand(Guid Id, string Kind, Guid UserId, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record UpdateLecturerRolesCommand(Guid Id, Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee, Guid? ActorId = null) : IRequest<RoundResult<RoundDto>>;
public record PreviewLecturerRolesCommand(Guid Id, IReadOnlyList<LecturerRoleImportRowDto> Rows) : IRequest<RoundResult<LecturerRolesPreviewResultDto>>;
public record ImportLecturerRolesCommand(Guid Id, IReadOnlyList<LecturerRoleImportRowDto> Rows, Guid? ActorId = null) : IRequest<RoundResult<LecturerRolesImportResultDto>>;

// Nhãn tiếng Việt, khóa JSON và quy tắc đợt (docs/DESIGN/03, PDR-029…PDR-034).
public static class RoundRules
{
    public const int MaxTextLength = 200;
    public const int MaxCodesPerRequest = 500;
    public const int MaxLecturerLoad = 50;
    // QĐ 159 Điều 4: mỗi CBHD tối đa 10 đề tài mỗi học kỳ; đợt mới mặc định mức này (chỉ cảnh báo, PDR-087).
    public const int DefaultLecturerLoadMax = 10;
    // PDR-084 mục 3: trần chung MVP là 2 sinh viên/nhóm (khoảng 1–2, mặc định 2).
    public const int MinGroupSize = 1;
    public const int MaxGroupSizeLimit = 2;
    public const int DefaultMaxGroupSize = 2;
    public const string MaxGroupSizeRangeMessage = "Số sinh viên tối đa mỗi nhóm từ 1 đến 2.";

    public static int EffectiveMaxGroupSize(int configured) =>
        Math.Clamp(configured, MinGroupSize, MaxGroupSizeLimit);

    public const string NotFoundMessage = "Không tìm thấy đợt.";
    public const string DuplicateNameMessage = "Tên đợt đã tồn tại. Đặt tên khác.";
    public const string NotDraftInfoMessage = "Đợt đã mở nên không sửa thông tin đợt được nữa.";
    public const string FinishedMessage = "Đợt đã kết thúc nên không sửa được nữa.";
    public const string OnlyDraftOpenMessage = "Chỉ mở được đợt Nháp.";
    public const string OnlyRunningFinishMessage = "Chỉ kết thúc được đợt đang diễn ra.";
    public const string OnlyDraftDeleteMessage = "Chỉ xóa được đợt Nháp.";
    public const string MilestonesIncompleteMessage = "Chưa mở được đợt: các mốc thời gian chưa đầy đủ hoặc chưa hợp lệ.";
    public const string OnlyRunningPublishMessage = "Chỉ công bố được danh sách đề tài của đợt đang diễn ra.";
    public const string AlreadyPublishedMessage = "Danh sách đề tài của đợt đã được công bố.";
    public const int MaxExtensionReasonLength = 800;
    public const string ExtendAfterPublishedMessage = "Đề tài của đợt đã được công bố, không gia hạn đăng ký được nữa.";
    public const string ExtendNeedsRegistrationMessage = "Mốc “Công bố đề tài · SV đăng ký” chưa có ngày, hãy đặt ngày ở tab Cấu hình.";
    public static string PendingTopicsMessage(int count) =>
        $"Còn {count} đề tài chưa công bố kết quả. Công bố hết ở trang Kết quả rồi mới kết thúc được đợt. Đề tài Không có nhóm không tính.";
    // Đồng bộ với frontend (roundUtils.registrationEndedMessage).
    public static string RegistrationEndedMessage(DateOnly end) =>
        $"Đã hết thời gian sinh viên đăng ký đề tài (hết ngày {end:dd/MM/yyyy}). Sửa mốc “Công bố đề tài · SV đăng ký” ở tab Cấu hình rồi công bố.";
    public const string InvalidKindMessage = "Loại người tham gia phải là lecturers hoặc students.";

    public static readonly string[] TopicStatuses =
        [
            "Chưa đăng ký", "Chờ GV duyệt", "Đã đăng ký", "Bị từ chối", "Đang thực hiện", "Đang cho điểm", "Đã cho điểm",
            "Có lệch điểm", "Đã xác nhận", "Đã hoàn tất", "Không đủ điều kiện công bố", "Không có nhóm"
        ];

    private static readonly Dictionary<MilestoneKey, string> MilestoneNames = new()
    {
        [MilestoneKey.TopicSubmission] = "GV gửi đề tài",
        [MilestoneKey.TopicRegistration] = "Công bố đề tài · SV đăng ký",
        [MilestoneKey.Outline] = "Đề cương",
        [MilestoneKey.Midterm] = "Báo cáo giữa kỳ",
        [MilestoneKey.Final] = "Báo cáo cuối kỳ",
        [MilestoneKey.ReviewSchedule] = "Lịch phản biện",
        [MilestoneKey.DefenseSchedule] = "Lịch bảo vệ",
        [MilestoneKey.Grading] = "Thời gian cho điểm",
        [MilestoneKey.Finalize] = "Chốt bản cuối · công bố"
    };

    private static readonly Dictionary<RoundStatus, string> StatusLabels = new()
    {
        [RoundStatus.Draft] = "Nháp",
        [RoundStatus.Running] = "Đang diễn ra",
        [RoundStatus.Finished] = "Đã kết thúc"
    };

    private static readonly Dictionary<NotifyAudience, string> AudienceLabels = new()
    {
        [NotifyAudience.Students] = "Sinh viên",
        [NotifyAudience.Lecturers] = "Giảng viên",
        [NotifyAudience.All] = "Tất cả"
    };

    public static IReadOnlyList<MilestoneKey> OrderedKeys { get; } = Enum.GetValues<MilestoneKey>().OrderBy(k => (int)k).ToList();

    public static string Name(MilestoneKey key) => MilestoneNames[key];
    public static string Label(RoundStatus status) => StatusLabels[status];
    public static string Label(NotifyAudience audience) => AudienceLabels[audience];
    // topicSubmission, topicRegistration, ...
    public static string KeyName(MilestoneKey key) => char.ToLowerInvariant(key.ToString()[0]) + key.ToString()[1..];

    public static bool TryParseKey(string? value, out MilestoneKey key)
    {
        key = default;
        var match = OrderedKeys.Where(k => KeyName(k) == value).Select(k => (MilestoneKey?)k).FirstOrDefault();
        if (match is null) return false;
        key = match.Value;
        return true;
    }

    public static bool TryParseAudience(string? value, out NotifyAudience audience)
    {
        audience = default;
        var match = AudienceLabels.Where(p => p.Value == value).Select(p => (NotifyAudience?)p.Key).FirstOrDefault();
        if (match is null) return false;
        audience = match.Value;
        return true;
    }

    // Bộ lọc trạng thái: rỗng hoặc "Tất cả" = mọi trạng thái.
    public static bool TryParseStatusFilter(string? value, out RoundStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value) || value.Trim() == "Tất cả") return true;
        var match = StatusLabels.Where(p => p.Value == value.Trim()).Select(p => (RoundStatus?)p.Key).FirstOrDefault();
        status = match;
        return match is not null;
    }

    public static bool TryParseKind(string? value, out ParticipantKind kind)
    {
        kind = value switch
        {
            "lecturers" => ParticipantKind.Lecturer,
            "students" => ParticipantKind.Student,
            _ => default
        };
        return value is "lecturers" or "students";
    }

    // Ngày hiện tại theo giờ Việt Nam (UTC+7): hạn mốc tính đến 23:59 của ngày kết thúc.
    public static DateOnly TodayVietnam(TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.AddHours(7));

    public static string KindLabel(ParticipantKind kind) => kind == ParticipantKind.Student ? "sinh viên" : "giảng viên";
    public static UserRole RoleOf(ParticipantKind kind) => kind == ParticipantKind.Student ? UserRole.Student : UserRole.Lecturer;

    public static string NormalizeText(string? value) => string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static string FormatDate(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    // Kiểm tra từng mốc theo thứ tự (cổng của validateMilestones phía frontend): bắt đầu <= kết thúc và
    // mốc sau không bắt đầu sớm hơn mốc trước (PDR-067). requireAll=true (cũ): mọi mốc phải đủ ngày;
    // false: mốc để trống cả hai ngày được bỏ qua.
    public static List<string> ValidateMilestones(IEnumerable<(MilestoneKey Key, string? Start, string? End)> milestones, bool requireAll)
    {
        var errors = new List<string>();
        var parsed = new Dictionary<MilestoneKey, (string Name, DateOnly Start, DateOnly End)>();

        foreach (var (key, rawStart, rawEnd) in milestones)
        {
            var name = Name(key);
            var start = rawStart?.Trim() ?? string.Empty;
            var end = rawEnd?.Trim() ?? string.Empty;
            if (start.Length == 0 && end.Length == 0)
            {
                if (requireAll) errors.Add($"{name}: Chưa đặt ngày bắt đầu và kết thúc.");
                continue;
            }
            if (!TryParseDate(start, out var s) || !TryParseDate(end, out var e))
            {
                errors.Add($"{name}: Nhập đủ ngày bắt đầu và ngày kết thúc.");
                continue;
            }
            if (s > e)
            {
                errors.Add($"{name}: Ngày kết thúc phải sau hoặc cùng ngày bắt đầu.");
                continue;
            }

            // PDR-067, PDR-085: Ngoại lệ mốc 8 so với ngày bắt đầu mốc 6 (hoặc mốc gần nhất trước 6), không so với mốc 7.
            // Mốc 9 không được bắt đầu trước ngày kết thúc mốc 7 (nếu mốc 7 trống thì so ngày bắt đầu mốc gần nhất trước 7).
            (string Name, DateOnly Date, bool UsesEndDate)? reference = null;
            if (key == MilestoneKey.Grading)
            {
                for (var k = MilestoneKey.ReviewSchedule; k >= MilestoneKey.TopicSubmission; k--)
                {
                    if (parsed.TryGetValue(k, out var p))
                    {
                        reference = (p.Name, p.Start, false);
                        break;
                    }
                }
            }
            else if (key == MilestoneKey.Finalize)
            {
                if (parsed.TryGetValue(MilestoneKey.DefenseSchedule, out var defense))
                {
                    reference = (defense.Name, defense.End, true);
                }
                else
                {
                    for (var k = MilestoneKey.ReviewSchedule; k >= MilestoneKey.TopicSubmission; k--)
                    {
                        if (parsed.TryGetValue(k, out var p))
                        {
                            reference = (p.Name, p.Start, false);
                            break;
                        }
                    }
                }
            }
            else
            {
                for (var k = key - 1; k >= MilestoneKey.TopicSubmission; k--)
                {
                    if (parsed.TryGetValue(k, out var p))
                    {
                        reference = (p.Name, p.Start, false);
                        break;
                    }
                }
            }

            if (reference is { } r && s < r.Date)
            {
                errors.Add(r.UsesEndDate
                    ? $"{name}: Mốc này bắt đầu trước ngày kết thúc mốc “{r.Name}”. Các mốc phải theo thứ tự thời gian."
                    : $"{name}: Mốc này bắt đầu trước mốc “{r.Name}”. Các mốc phải theo thứ tự thời gian.");
                continue;
            }

            parsed[key] = (name, s, e);
        }
        return errors;
    }

    // PDR-041: hạn trễ riêng của từng mốc Đề cương/Giữa kỳ/Cuối kỳ phải sau hạn thường. requireWhenEnabled=true
    // (mở đợt, đợt đang diễn ra): mốc bật "Cho nộp trễ" bắt buộc có hạn trễ; false (đợt Nháp): được để trống.
    public static List<string> ValidateLateDeadlines(
        IEnumerable<(MilestoneKey Key, string? End, bool? AllowLate, string? LateEnd)> milestones, bool requireWhenEnabled)
    {
        var errors = new List<string>();
        foreach (var (key, rawEnd, allowLate, rawLate) in milestones)
        {
            if (!ThesisRound.HasLateToggle(key)) continue;
            var name = Name(key);
            var late = rawLate?.Trim() ?? string.Empty;
            if (late.Length == 0)
            {
                // Mốc chưa có ngày kết thúc đã bị báo ở kiểm tra ngày; không báo thêm lỗi hạn trễ cho mốc đó.
                if (requireWhenEnabled && allowLate == true && TryParseDate(rawEnd, out _))
                    errors.Add($"{name}: Bật “Cho nộp trễ” thì phải đặt hạn nộp trễ sau ngày kết thúc.");
                continue;
            }
            if (!TryParseDate(late, out var lateDate))
                errors.Add($"{name}: Hạn nộp trễ không đúng định dạng ngày.");
            else if (!TryParseDate(rawEnd, out var end))
                errors.Add($"{name}: Đặt ngày kết thúc trước khi đặt hạn nộp trễ.");
            else if (lateDate <= end)
                errors.Add($"{name}: Hạn nộp trễ phải sau ngày kết thúc của mốc.");
        }
        return errors;
    }
}

public abstract class RoundTextValidator<T> : AbstractValidator<T>
{
    protected void RulesFor(Func<T, string?> name, Func<T, string?> program, Func<T, string?> periodLabel)
    {
        RuleFor(x => name(x)).Must(n => RoundRules.NormalizeText(n).Length > 0).WithMessage("Nhập tên đợt.")
            .Must(n => RoundRules.NormalizeText(n).Length <= RoundRules.MaxTextLength)
            .WithMessage($"Tên đợt tối đa {RoundRules.MaxTextLength} ký tự.");
        RuleFor(x => program(x)).Must(p => p is not null && ThesisRound.Programs.Contains(p.Trim())).WithMessage("Chọn chương trình.");
        RuleFor(x => periodLabel(x)).Must(p => RoundRules.NormalizeText(p).Length > 0).WithMessage("Nhập học kỳ hoặc khóa.")
            .Must(p => RoundRules.NormalizeText(p).Length <= RoundRules.MaxTextLength)
            .WithMessage($"Học kỳ hoặc khóa tối đa {RoundRules.MaxTextLength} ký tự.");
    }
}

public sealed class CreateRoundValidator : RoundTextValidator<CreateRoundCommand>
{
    public CreateRoundValidator()
    {
        RuleFor(x => x.Round).NotNull();
        When(x => x.Round is not null, () =>
        {
            RulesFor(x => x.Round.Name, x => x.Round.Program, x => x.Round.PeriodLabel);
            RuleFor(x => x.Round.CopyFromId)
                .Must(id => string.IsNullOrWhiteSpace(id) || Guid.TryParse(id, out _)).WithMessage("Đợt nguồn không hợp lệ.");
        });
    }
}

public sealed class UpdateRoundValidator : RoundTextValidator<UpdateRoundCommand>
{
    public UpdateRoundValidator()
    {
        RuleFor(x => x.Round).NotNull();
        When(x => x.Round is not null, () =>
        {
            RulesFor(x => x.Round.Name, x => x.Round.Program, x => x.Round.PeriodLabel);
            RuleFor(x => x.Round.LecturerLoadMin).InclusiveBetween(0, RoundRules.MaxLecturerLoad)
                .WithMessage($"Số đề tài tối thiểu từ 0 đến {RoundRules.MaxLecturerLoad}.");
            RuleFor(x => x.Round.LecturerLoadMax).InclusiveBetween(0, RoundRules.MaxLecturerLoad)
                .WithMessage($"Số đề tài tối đa từ 0 đến {RoundRules.MaxLecturerLoad}.");
            // 0 = chưa đặt mức nên chỉ so khi cả hai đều đã đặt.
            RuleFor(x => x.Round).Must(r => r.LecturerLoadMin is not > 0 || r.LecturerLoadMax is not > 0 || r.LecturerLoadMin <= r.LecturerLoadMax)
                .WithMessage("Số đề tài tối thiểu không được lớn hơn tối đa.").OverridePropertyName("lecturerLoad");
            RuleFor(x => x.Round.MaxGroupSize)
                .Must(size => !size.HasValue || (size.Value >= RoundRules.MinGroupSize && size.Value <= RoundRules.MaxGroupSizeLimit))
                .WithMessage(RoundRules.MaxGroupSizeRangeMessage);
        });
    }
}

public sealed class UpdateRoundGradingValidator : AbstractValidator<UpdateRoundGradingCommand>
{
    public UpdateRoundGradingValidator()
    {
        RuleFor(x => x.Input).NotNull();
        When(x => x.Input is not null, () =>
        {
            RuleFor(x => x.Input.WeightChair).Must(BeWeight).WithMessage("Hệ số Chủ tịch phải là số nguyên từ 0 đến 100.");
            RuleFor(x => x.Input.WeightSecretary).Must(BeWeight).WithMessage("Hệ số Thư ký phải là số nguyên từ 0 đến 100.");
            RuleFor(x => x.Input.WeightSupervisor).Must(BeWeight).WithMessage("Hệ số Hướng dẫn phải là số nguyên từ 0 đến 100.");
            RuleFor(x => x.Input.WeightReviewer).Must(BeWeight).WithMessage("Hệ số Phản biện phải là số nguyên từ 0 đến 100.");
            RuleFor(x => x.Input)
                .Must(i => i.WeightChair + i.WeightSecretary + i.WeightSupervisor + i.WeightReviewer > 0)
                .WithMessage("Tổng bốn hệ số điểm phải lớn hơn 0.")
                .OverridePropertyName("weights")
                .When(x => BeWeight(x.Input.WeightChair) && BeWeight(x.Input.WeightSecretary)
                    && BeWeight(x.Input.WeightSupervisor) && BeWeight(x.Input.WeightReviewer));
            RuleFor(x => x.Input.DeviationThreshold).GreaterThan(0).WithMessage("Ngưỡng lệch điểm phải lớn hơn 0.")
                .LessThanOrEqualTo(10).WithMessage("Ngưỡng lệch điểm tối đa là 10.");
            RuleFor(x => x.Input.ExcellentMin).Must(BeGradeBound).WithMessage("Cận Xuất sắc phải từ 0 đến 10, tối đa 2 chữ số thập phân.");
            RuleFor(x => x.Input.GoodMin).Must(BeGradeBound).WithMessage("Cận Giỏi phải từ 0 đến 10, tối đa 2 chữ số thập phân.");
            RuleFor(x => x.Input.FairMin).Must(BeGradeBound).WithMessage("Cận Khá phải từ 0 đến 10, tối đa 2 chữ số thập phân.");
            RuleFor(x => x.Input.AverageMin).Must(BeGradeBound).WithMessage("Cận Trung bình phải từ 0 đến 10, tối đa 2 chữ số thập phân.");
        });
    }

    private static bool BeWeight(decimal weight) =>
        weight >= 0 && weight <= 100 && decimal.Truncate(weight) == weight;

    private static bool BeGradeBound(decimal? bound) =>
        bound is not { } value || (value >= 0 && value <= 10 && decimal.Round(value, 2) == value);
}

public sealed class GetRoundsValidator : AbstractValidator<GetRoundsQuery>
{
    public GetRoundsValidator()
    {
        RuleFor(x => x.Status).Must(s => RoundRules.TryParseStatusFilter(s, out _))
            .WithMessage("Trạng thái phải là Nháp, Đang diễn ra, Đã kết thúc hoặc Tất cả.");
    }
}

public sealed class ExtendRegistrationValidator : AbstractValidator<ExtendRegistrationCommand>
{
    public ExtendRegistrationValidator()
    {
        RuleFor(x => x.Input).NotNull();
        When(x => x.Input is not null, () =>
        {
            RuleFor(x => x.Input.NewEndDate).Must(d => RoundRules.TryParseDate(d, out _))
                .WithMessage("Nhập hạn đăng ký mới theo dạng yyyy-MM-dd.");
            RuleFor(x => x.Input.Reason).Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Nhập lý do gia hạn.")
                .Must(r => r is null || r.Trim().Length <= RoundRules.MaxExtensionReasonLength)
                .WithMessage($"Lý do tối đa {RoundRules.MaxExtensionReasonLength} ký tự.");
        });
    }
}

public sealed class UpdateRoundMilestonesValidator : AbstractValidator<UpdateRoundMilestonesCommand>
{
    public UpdateRoundMilestonesValidator()
    {
        RuleFor(x => x.Input).NotNull();
        When(x => x.Input is not null, () =>
        {
            RuleFor(x => x.Input.Milestones).NotNull().WithMessage("Thiếu danh sách mốc.");
            RuleForEach(x => x.Input.Milestones).NotNull().WithMessage("Mốc không hợp lệ.").ChildRules(m =>
            {
                m.RuleFor(i => i.Key).Must(k => RoundRules.TryParseKey(k, out _)).WithMessage(i => $"Khóa mốc không hợp lệ: {i.Key}.");
                m.RuleFor(i => i.RemindDaysBefore).Must(d => d is null || ReminderRules.AllowedDays.Contains(d.Value))
                    .WithMessage("Nhắc trước hạn chỉ nhận 1, 3, 7 ngày hoặc không nhắc (0).");
                m.RuleFor(i => i.NotifyAudience).Must(a => RoundRules.TryParseAudience(a, out _))
                    .WithMessage("Đối tượng thông báo phải là Sinh viên, Giảng viên hoặc Tất cả.");
            });
            RuleFor(x => x.Input.Milestones).Must(list => list is null || list.Any(m => m is null)
                    || (list.Count == RoundRules.OrderedKeys.Count && list.Select(m => m.Key).Distinct().Count() == list.Count))
                .WithMessage("Cần đủ 9 mốc, mỗi mốc đúng một lần.");
        });
    }
}

