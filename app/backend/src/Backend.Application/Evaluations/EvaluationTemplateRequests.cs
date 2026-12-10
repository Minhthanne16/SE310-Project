using System.Text.RegularExpressions;
using Backend.Application.Common;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Backend.Application.Evaluations;

public enum EvaluationResultStatus { Ok, Created, NotFound, Conflict, Invalid }

public sealed record EvaluationResult<T>(EvaluationResultStatus Status, ApiResponse<T> Response)
{
    public static EvaluationResult<T> Ok(T data, string message = "Thao tác thành công") =>
        new(EvaluationResultStatus.Ok, ApiResponse<T>.Ok(data, message));

    public static EvaluationResult<T> Fail(EvaluationResultStatus status, string message, List<string>? errors = null) =>
        new(status, ApiResponse<T>.Fail(message, errors));
}

public record GetEvaluationTemplatesQuery : IRequest<ApiResponse<IReadOnlyList<EvaluationTemplateDto>>>;
public record GetEvaluationTemplateQuery(Guid Id) : IRequest<EvaluationResult<EvaluationTemplateDto>>;
public record CreateEvaluationTemplateCommand(EvaluationTemplateInputDto Template) : IRequest<EvaluationResult<EvaluationTemplateDto>>;
public record UpdateEvaluationTemplateCommand(Guid Id, EvaluationTemplateInputDto Template, Guid? ActorId = null) : IRequest<EvaluationResult<EvaluationTemplateDto>>;
public record ChangeEvaluationTemplateStatusCommand(Guid Id, string Status, Guid? ActorId = null) : IRequest<EvaluationResult<EvaluationTemplateDto>>;
// Giữ tham số cũ để tương thích API; không cho phép bỏ qua điều kiện xóa.
public record DeleteEvaluationTemplateCommand(Guid Id, bool RemoveAssignments = false) : IRequest<EvaluationResult<bool>>;
public record GetEvaluationAssignmentsQuery(string? RoundId) : IRequest<ApiResponse<IReadOnlyList<EvaluationAssignmentDto>>>;
public record AssignEvaluationTemplateCommand(string RoundId, string Role, Guid TemplateId) : IRequest<EvaluationResult<EvaluationAssignmentDto>>;
public record UnassignEvaluationTemplateCommand(string RoundId, string Role) : IRequest<EvaluationResult<bool>>;

// Quy tắc cấu trúc phiếu (docs/DESIGN/03, nghiệp vụ mục Quản lý mẫu phiếu).
public static partial class EvaluationTemplateRules
{
    public const int MaxNameLength = 200;
    // Theo ô mô tả của design (maxlength 500); cột database rộng hơn để dư địa.
    public const int MaxDescriptionLength = 500;
    public const int MaxCriteria = 50;
    public const int MaxSubCriteria = 50;
    public const decimal MaxTemplateScore = 100m;
    // PDR-035: mẫu đưa vào dùng hoặc gán mới phải có tổng điểm đúng 10. Mẫu thang khác đã gán từ trước vẫn chấm tiếp.
    public const decimal UsableScore = ThesisScore.Scale;
    public const string UsableScoreMessage = "Tổng điểm của mẫu phải đúng 10 mới đưa vào dùng hoặc gán được.";

    // Lưu mã đợt ở dạng chuẩn (chữ thường, có gạch nối) như ThesisRound.Id.ToString(); chuỗi không phải GUID giữ nguyên.
    public static string NormalizeRoundId(string roundId) => Guid.TryParse(roundId, out var id) ? id.ToString() : roundId;

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    public static partial Regex RoundIdPattern();

    // Chỉ nhận tên enum (không nhận số) để hợp đồng API rõ ràng.
    public static bool TryParseStatus(string? value, out EvaluationTemplateStatus status)
    {
        status = default;
        return IsName(value) && Enum.TryParse(value, ignoreCase: false, out status) && Enum.IsDefined(status);
    }

    public static bool TryParseRole(string? value, out GradingRole role)
    {
        role = default;
        return IsName(value) && Enum.TryParse(value, ignoreCase: false, out role) && Enum.IsDefined(role);
    }

    private static bool IsName(string? value) => !string.IsNullOrEmpty(value) && value.All(char.IsAsciiLetter);

    public static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    // Trùng tên tiêu chí luôn bị chặn. Mẫu nháp cho điểm 0 và chưa khớp tổng. Mẫu không
    // phải nháp (đủ điều kiện sử dụng) phải đầy đủ: có tiêu chí, mỗi tiêu chí có hạng mục
    // con, điểm > 0 và các tổng điểm khớp nhau.
    // requireScale: đang đưa mẫu vào dùng (không áp khi chỉ đóng mẫu cũ).
    public static List<string> Check(decimal maxScore, IReadOnlyList<EvaluationCriterionInputDto> criteria, bool requireComplete,
        bool requireScale = false)
    {
        var errors = new List<string>();
        foreach (var name in Duplicates(criteria.Select(c => c.Name)))
            errors.Add($"Trùng tên tiêu chí chung \"{name}\".");
        foreach (var criterion in criteria)
            foreach (var name in Duplicates(criterion.SubCriteria.Select(s => s.Name)))
                errors.Add($"Trùng tên hạng mục con \"{name}\" trong tiêu chí \"{Clean(criterion.Name)}\".");

        if (!requireComplete) return errors;

        if (requireScale && maxScore != UsableScore) errors.Add(UsableScoreMessage);
        if (criteria.Count == 0)
        {
            errors.Add("Mẫu phải có ít nhất một tiêu chí chung.");
            return errors;
        }
        var total = criteria.Sum(c => c.MaxScore);
        if (total != maxScore)
            errors.Add($"Tổng điểm tiêu chí chung ({Format(total)}) phải bằng thang điểm phiếu ({Format(maxScore)}).");
        foreach (var criterion in criteria)
        {
            var name = Clean(criterion.Name);
            if (criterion.MaxScore <= 0)
                errors.Add($"Điểm tiêu chí \"{name}\" phải lớn hơn 0.");
            foreach (var sub in criterion.SubCriteria.Where(s => s.MaxScore <= 0))
                errors.Add($"Điểm hạng mục \"{Clean(sub.Name)}\" trong tiêu chí \"{name}\" phải lớn hơn 0.");
            if (criterion.SubCriteria.Count == 0)
            {
                errors.Add($"Tiêu chí \"{name}\" phải có ít nhất một hạng mục con.");
                continue;
            }
            var subTotal = criterion.SubCriteria.Sum(s => s.MaxScore);
            if (subTotal != criterion.MaxScore)
                errors.Add($"Tổng điểm hạng mục con của \"{name}\" ({Format(subTotal)}) phải bằng điểm tiêu chí ({Format(criterion.MaxScore)}).");
        }
        return errors;
    }

    public static List<string> Check(EvaluationTemplate template, bool requireComplete, bool requireScale = false) =>
        Check(template.MaxScore, template.Criteria.OrderBy(c => c.SortOrder).Select(c => new EvaluationCriterionInputDto
        {
            Name = c.Name,
            MaxScore = c.MaxScore,
            SubCriteria = c.SubCriteria.OrderBy(s => s.SortOrder)
                .Select(s => new EvaluationSubCriterionInputDto { Name = s.Name, MaxScore = s.MaxScore }).ToList()
        }).ToList(), requireComplete, requireScale);

    // Chuyển trạng thái hợp lệ: Nháp ⇄ Đủ điều kiện (Active), Active ⇄ Đã đóng. Closed không về Nháp.
    // Mẫu đang được gán không được về Nháp (kiểm ở handler).
    public static bool CanTransition(EvaluationTemplateStatus from, EvaluationTemplateStatus to) =>
        from == to || (from, to) switch
        {
            (EvaluationTemplateStatus.Draft, EvaluationTemplateStatus.Active) => true,
            (EvaluationTemplateStatus.Active, EvaluationTemplateStatus.Draft) => true,
            (EvaluationTemplateStatus.Active, EvaluationTemplateStatus.Closed) => true,
            (EvaluationTemplateStatus.Closed, EvaluationTemplateStatus.Active) => true,
            _ => false
        };

    private static IEnumerable<string> Duplicates(IEnumerable<string> names) =>
        names.Select(Clean).Where(n => n.Length > 0)
            .GroupBy(n => n.ToUpperInvariant())
            .Where(g => g.Count() > 1)
            .Select(g => g.First());

    private static string Clean(string? name) => (name ?? string.Empty).Trim();

    // Dấu chấm thập phân (DESIGN/02, 2026-12-06).
    private static string Format(decimal value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}

public abstract class EvaluationTemplateInputValidator<T> : AbstractValidator<T>
{
    protected void RulesFor(Func<T, EvaluationTemplateInputDto> select, params EvaluationTemplateStatus[] allowedStatuses)
    {
        RuleFor(x => select(x).Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Nhập tên mẫu phiếu.")
            .Must(n => (n ?? string.Empty).Trim().Length <= EvaluationTemplateRules.MaxNameLength)
            .WithMessage($"Tên mẫu phiếu tối đa {EvaluationTemplateRules.MaxNameLength} ký tự.");
        RuleFor(x => select(x).Description).Must(d => (d ?? string.Empty).Trim().Length <= EvaluationTemplateRules.MaxDescriptionLength)
            .WithMessage($"Mô tả tối đa {EvaluationTemplateRules.MaxDescriptionLength} ký tự.");
        RuleFor(x => select(x).MaxScore).GreaterThan(0).WithMessage("Thang điểm phiếu phải lớn hơn 0.")
            .LessThanOrEqualTo(EvaluationTemplateRules.MaxTemplateScore)
            .WithMessage($"Thang điểm phiếu tối đa {EvaluationTemplateRules.MaxTemplateScore:0}.")
            .Must(EvaluationTemplateRules.HasAtMostTwoDecimals).WithMessage("Thang điểm phiếu tối đa hai chữ số thập phân.");
        RuleFor(x => select(x).Status)
            .Must(s => EvaluationTemplateRules.TryParseStatus(s, out var status) && allowedStatuses.Contains(status))
            .WithMessage($"Trạng thái phải là một trong: {string.Join(", ", allowedStatuses)}.");
        RuleFor(x => select(x).Criteria).NotNull().WithMessage("Thiếu danh sách tiêu chí.")
            .Must(c => c is null || c.Count <= EvaluationTemplateRules.MaxCriteria)
            .WithMessage($"Mẫu có tối đa {EvaluationTemplateRules.MaxCriteria} tiêu chí chung.");
        RuleForEach(x => select(x).Criteria).NotNull().WithMessage("Tiêu chí không hợp lệ.").ChildRules(criterion =>
        {
            criterion.RuleFor(c => c.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Nhập tên tiêu chí chung.")
                .Must(n => (n ?? string.Empty).Trim().Length <= EvaluationTemplateRules.MaxNameLength)
                .WithMessage($"Tên tiêu chí tối đa {EvaluationTemplateRules.MaxNameLength} ký tự.");
            criterion.RuleFor(c => c.Description).Must(d => (d ?? string.Empty).Trim().Length <= EvaluationTemplateRules.MaxDescriptionLength)
                .WithMessage($"Mô tả tiêu chí tối đa {EvaluationTemplateRules.MaxDescriptionLength} ký tự.");
            criterion.RuleFor(c => c.MaxScore).GreaterThanOrEqualTo(0).WithMessage("Điểm tiêu chí chung không được âm.")
                .LessThanOrEqualTo(EvaluationTemplateRules.MaxTemplateScore)
                .WithMessage($"Điểm tiêu chí chung tối đa {EvaluationTemplateRules.MaxTemplateScore:0}.")
                .Must(EvaluationTemplateRules.HasAtMostTwoDecimals).WithMessage("Điểm tiêu chí tối đa hai chữ số thập phân.");
            criterion.RuleFor(c => c.SubCriteria).NotNull().WithMessage("Thiếu danh sách hạng mục con.")
                .Must(s => s is null || s.Count <= EvaluationTemplateRules.MaxSubCriteria)
                .WithMessage($"Mỗi tiêu chí có tối đa {EvaluationTemplateRules.MaxSubCriteria} hạng mục con.");
            criterion.RuleForEach(c => c.SubCriteria).NotNull().WithMessage("Hạng mục con không hợp lệ.").ChildRules(sub =>
            {
                sub.RuleFor(s => s.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Nhập tên hạng mục con.")
                    .Must(n => (n ?? string.Empty).Trim().Length <= EvaluationTemplateRules.MaxNameLength)
                    .WithMessage($"Tên hạng mục con tối đa {EvaluationTemplateRules.MaxNameLength} ký tự.");
                sub.RuleFor(s => s.MaxScore).GreaterThanOrEqualTo(0).WithMessage("Điểm hạng mục con không được âm.")
                    .LessThanOrEqualTo(EvaluationTemplateRules.MaxTemplateScore)
                    .WithMessage($"Điểm hạng mục con tối đa {EvaluationTemplateRules.MaxTemplateScore:0}.")
                    .Must(EvaluationTemplateRules.HasAtMostTwoDecimals).WithMessage("Điểm hạng mục con tối đa hai chữ số thập phân.");
            });
        });
        // Quy tắc tổng điểm chỉ chạy khi cấu trúc đã hợp lệ để tránh báo lỗi trùng lặp.
        RuleFor(x => select(x)).Custom((input, context) =>
        {
            if (input.Criteria is null || input.Criteria.Any(c => c?.SubCriteria is null || c.SubCriteria.Any(s => s is null))) return;
            var parsed = EvaluationTemplateRules.TryParseStatus(input.Status, out var status);
            var complete = !parsed || status != EvaluationTemplateStatus.Draft;
            var inUse = parsed && status == EvaluationTemplateStatus.Active;
            foreach (var error in EvaluationTemplateRules.Check(input.MaxScore, input.Criteria, complete, inUse))
                context.AddFailure(error);
        });
    }
}

public sealed class CreateEvaluationTemplateValidator : EvaluationTemplateInputValidator<CreateEvaluationTemplateCommand>
{
    public CreateEvaluationTemplateValidator()
    {
        RuleFor(x => x.Template).NotNull();
        When(x => x.Template is not null, () =>
            RulesFor(x => x.Template, EvaluationTemplateStatus.Draft, EvaluationTemplateStatus.Active));
    }
}

public sealed class UpdateEvaluationTemplateValidator : EvaluationTemplateInputValidator<UpdateEvaluationTemplateCommand>
{
    public UpdateEvaluationTemplateValidator()
    {
        RuleFor(x => x.Template).NotNull();
        When(x => x.Template is not null, () =>
            RulesFor(x => x.Template, EvaluationTemplateStatus.Draft, EvaluationTemplateStatus.Active, EvaluationTemplateStatus.Closed));
    }
}

public sealed class ChangeEvaluationTemplateStatusValidator : AbstractValidator<ChangeEvaluationTemplateStatusCommand>
{
    public ChangeEvaluationTemplateStatusValidator()
    {
        RuleFor(x => x.Status).Must(s => EvaluationTemplateRules.TryParseStatus(s, out _))
            .WithMessage("Trạng thái phải là Draft, Active hoặc Closed.");
    }
}

public sealed class AssignEvaluationTemplateValidator : AbstractValidator<AssignEvaluationTemplateCommand>
{
    public AssignEvaluationTemplateValidator()
    {
        RuleFor(x => x.RoundId).Must(r => r is not null && EvaluationTemplateRules.RoundIdPattern().IsMatch(r))
            .WithMessage("Mã đợt không hợp lệ.");
        RuleFor(x => x.Role).Must(r => EvaluationTemplateRules.TryParseRole(r, out _))
            .WithMessage("Vai trò chấm phải là Supervisor, Reviewer hoặc Committee.");
        RuleFor(x => x.TemplateId).NotEmpty().WithMessage("Chọn mẫu phiếu.");
    }
}

public sealed class UnassignEvaluationTemplateValidator : AbstractValidator<UnassignEvaluationTemplateCommand>
{
    public UnassignEvaluationTemplateValidator()
    {
        RuleFor(x => x.RoundId).Must(r => r is not null && EvaluationTemplateRules.RoundIdPattern().IsMatch(r))
            .WithMessage("Mã đợt không hợp lệ.");
        RuleFor(x => x.Role).Must(r => EvaluationTemplateRules.TryParseRole(r, out _))
            .WithMessage("Vai trò chấm phải là Supervisor, Reviewer hoặc Committee.");
    }
}

public sealed class GetEvaluationAssignmentsValidator : AbstractValidator<GetEvaluationAssignmentsQuery>
{
    public GetEvaluationAssignmentsValidator()
    {
        RuleFor(x => x.RoundId).Must(r => r is null || EvaluationTemplateRules.RoundIdPattern().IsMatch(r))
            .WithMessage("Mã đợt không hợp lệ.");
    }
}

internal static class EvaluationMapping
{
    public const string NotFoundMessage = "Không tìm thấy mẫu phiếu.";
    public const string DuplicateNameMessage = "Tên mẫu phiếu đã tồn tại. Đặt tên khác.";
    public const string CannotTransitionMessage = "Mẫu đã đóng không chuyển về nháp.";
    public const string RoundNotFoundMessage = "Không tìm thấy đợt khóa luận.";
    public const string FinishedRoundAssignmentMessage = "Đợt đã kết thúc nên không gán hoặc gỡ mẫu phiếu được.";
    public const string AssignedKeepValidMessage = "Phiên bản mẫu đã được khóa. Hãy tạo phiên bản mới để chỉnh sửa.";
    public const string ScoredAssignmentMessage =
        "Đợt đã có phiếu điểm dùng mẫu của vai trò này; không đổi hay gỡ mẫu đang dùng (PDR-026).";

    public static EvaluationTemplateDto ToDto(EvaluationTemplate template, IEnumerable<EvaluationTemplateAssignment> assignments, IEnumerable<EvaluationTemplateAssignmentHistory> history) => new()
    {
        Id = template.Id,
        Name = template.Name,
        Description = template.Description,
        MaxScore = template.MaxScore,
        Status = template.Status.ToString(),
        IsVersionLocked = template.IsVersionLocked,
        SourceTemplateId = template.SourceTemplateId,
        Criteria = template.Criteria.OrderBy(c => c.SortOrder).Select(c => new EvaluationCriterionDto
        {
            Id = c.Id,
            Name = c.Name,
            Description = c.Description,
            MaxScore = c.MaxScore,
            SubCriteria = c.SubCriteria.OrderBy(s => s.SortOrder)
                .Select(s => new EvaluationSubCriterionDto { Id = s.Id, Name = s.Name, MaxScore = s.MaxScore }).ToList()
        }).ToList(),
        Assignments = assignments.Where(a => a.TemplateId == template.Id)
            .OrderBy(a => a.RoundId, StringComparer.Ordinal).ThenBy(a => a.Role)
            .Select(a => new EvaluationTemplateUsageDto { RoundId = a.RoundId, Role = a.Role.ToString() }).ToList(),
        AssignmentHistory = history.Where(h => h.TemplateId == template.Id)
            .OrderByDescending(h => h.CreatedAt).ThenBy(h => h.Id)
            .Select(h => new EvaluationAssignmentHistoryDto
            {
                Id = h.Id, RoundId = h.RoundId, Role = h.Role.ToString(),
                AssignedAt = h.CreatedAt, EndedAt = h.EndedAt, IsLegacyUncertain = h.IsLegacyUncertain
            }).ToList(),
        CreatedAt = template.CreatedAt,
        UpdatedAt = template.UpdatedAt
    };

    // PDR-028: lưu người và thời điểm đổi trạng thái (đóng, mở lại).
    public static EvaluationTemplateStatusChange StatusChange(Guid templateId, EvaluationTemplateStatus from,
        EvaluationTemplateStatus to, Guid? actorId, TimeProvider clock) => new()
    {
        TemplateId = templateId, FromStatus = from, ToStatus = to, ActorUserId = actorId, CreatedAt = clock.GetUtcNow().UtcDateTime
    };

    public static EvaluationStatusChangeDto ToDto(EvaluationTemplateStatusChange change) => new()
    {
        From = change.FromStatus.ToString(),
        To = change.ToStatus.ToString(),
        ActorUserId = change.ActorUserId,
        ActorName = change.Actor?.FullName,
        ChangedAt = DateTime.SpecifyKind(change.CreatedAt, DateTimeKind.Utc)
    };

    public static EvaluationAssignmentDto ToDto(EvaluationTemplateAssignment assignment, string templateName) => new()
    {
        RoundId = assignment.RoundId,
        Role = assignment.Role.ToString(),
        TemplateId = assignment.TemplateId,
        TemplateName = templateName
    };

    public static List<EvaluationCriterion> ToCriteria(Guid templateId, IEnumerable<EvaluationCriterionInputDto> input) =>
        input.Select((c, i) =>
        {
            var criterion = new EvaluationCriterion
            {
                TemplateId = templateId,
                Name = c.Name.Trim(),
                Description = TrimToNull(c.Description),
                MaxScore = c.MaxScore,
                SortOrder = i
            };
            criterion.SubCriteria = c.SubCriteria.Select((s, j) => new EvaluationSubCriterion
            {
                CriterionId = criterion.Id,
                Name = s.Name.Trim(),
                MaxScore = s.MaxScore,
                SortOrder = j
            }).ToList();
            return criterion;
        }).ToList();

    public static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class GetEvaluationTemplatesHandler(IEvaluationTemplateRepository repository)
    : IRequestHandler<GetEvaluationTemplatesQuery, ApiResponse<IReadOnlyList<EvaluationTemplateDto>>>
{
    public async Task<ApiResponse<IReadOnlyList<EvaluationTemplateDto>>> Handle(GetEvaluationTemplatesQuery request, CancellationToken cancellationToken)
    {
        var templates = await repository.GetAllAsync(cancellationToken);
        var assignments = await repository.GetAssignmentsAsync(null, cancellationToken);
        var history = await repository.GetAssignmentHistoryAsync(null, cancellationToken);
        return ApiResponse<IReadOnlyList<EvaluationTemplateDto>>.Ok(templates.Select(t => EvaluationMapping.ToDto(t, assignments, history)).ToList());
    }
}

public sealed class GetEvaluationTemplateHandler(IEvaluationTemplateRepository repository)
    : IRequestHandler<GetEvaluationTemplateQuery, EvaluationResult<EvaluationTemplateDto>>
{
    public async Task<EvaluationResult<EvaluationTemplateDto>> Handle(GetEvaluationTemplateQuery request, CancellationToken cancellationToken)
    {
        var template = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (template is null)
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.NotFoundMessage);
        var assignments = await repository.GetAssignmentsOfTemplateAsync(template.Id, cancellationToken);
        var history = await repository.GetAssignmentHistoryAsync(template.Id, cancellationToken);
        var dto = EvaluationMapping.ToDto(template, assignments, history);
        dto.StatusHistory = (await repository.GetStatusHistoryAsync(template.Id, cancellationToken)).Select(EvaluationMapping.ToDto).ToList();
        return EvaluationResult<EvaluationTemplateDto>.Ok(dto);
    }
}

public sealed class CreateEvaluationTemplateHandler(IEvaluationTemplateRepository repository)
    : IRequestHandler<CreateEvaluationTemplateCommand, EvaluationResult<EvaluationTemplateDto>>
{
    public async Task<EvaluationResult<EvaluationTemplateDto>> Handle(CreateEvaluationTemplateCommand request, CancellationToken cancellationToken)
    {
        var input = request.Template;
        if (input.SourceTemplateId is { } sourceId)
        {
            var source = await repository.GetByIdAsync(sourceId, cancellationToken);
            if (source is null)
                return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.NotFoundMessage);
            if (!source.IsVersionLocked)
                return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, "Chỉ tạo phiên bản mới từ mẫu đã khóa.");
        }
        var name = input.Name.Trim();
        var normalized = EvaluationTemplate.NormalizeName(name);
        if (await repository.NameExistsAsync(normalized, null, cancellationToken))
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.DuplicateNameMessage);

        EvaluationTemplateRules.TryParseStatus(input.Status, out var status);
        var template = new EvaluationTemplate
        {
            Name = name,
            NormalizedName = normalized,
            Description = EvaluationMapping.TrimToNull(input.Description),
            MaxScore = input.MaxScore,
            SourceTemplateId = input.SourceTemplateId,
            Status = status
        };
        template.Criteria = EvaluationMapping.ToCriteria(template.Id, input.Criteria);

        try
        {
            await repository.AddAsync(template, cancellationToken);
        }
        catch (DuplicateEvaluationTemplateNameException)
        {
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.DuplicateNameMessage);
        }
        return new(EvaluationResultStatus.Created,
            ApiResponse<EvaluationTemplateDto>.Ok(EvaluationMapping.ToDto(template, [], []), "Đã tạo mẫu phiếu"));
    }
}

public sealed class UpdateEvaluationTemplateHandler(IEvaluationTemplateRepository repository, TimeProvider clock)
    : IRequestHandler<UpdateEvaluationTemplateCommand, EvaluationResult<EvaluationTemplateDto>>
{
    public Task<EvaluationResult<EvaluationTemplateDto>> Handle(UpdateEvaluationTemplateCommand request, CancellationToken cancellationToken) =>
        repository.WithTemplateLockAsync(request.Id, async () =>
    {
        var input = request.Template;
        var template = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (template is null)
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.NotFoundMessage);

        if (template.IsVersionLocked)
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, EvaluationMapping.AssignedKeepValidMessage);
        if (input.SourceTemplateId is { } sourceId && sourceId != template.SourceTemplateId)
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, "Không thể đổi phiên bản nguồn của mẫu phiếu.");

        EvaluationTemplateRules.TryParseStatus(input.Status, out var status);
        if (!EvaluationTemplateRules.CanTransition(template.Status, status))
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, EvaluationMapping.CannotTransitionMessage);
        var name = input.Name.Trim();
        var normalized = EvaluationTemplate.NormalizeName(name);
        if (await repository.NameExistsAsync(normalized, template.Id, cancellationToken))
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.DuplicateNameMessage);

        var previousStatus = template.Status;
        template.Name = name;
        template.NormalizedName = normalized;
        template.Description = EvaluationMapping.TrimToNull(input.Description);
        template.MaxScore = input.MaxScore;
        template.Status = status;
        template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        var criteria = EvaluationMapping.ToCriteria(template.Id, input.Criteria);

        try
        {
            if (previousStatus != status)
                repository.AddStatusChange(EvaluationMapping.StatusChange(template.Id, previousStatus, status, request.ActorId, clock));
            await repository.UpdateAsync(template, criteria, cancellationToken);
        }
        catch (DuplicateEvaluationTemplateNameException)
        {
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.DuplicateNameMessage);
        }
        var assignments = await repository.GetAssignmentsOfTemplateAsync(template.Id, cancellationToken);
        var history = await repository.GetAssignmentHistoryAsync(template.Id, cancellationToken);
        return EvaluationResult<EvaluationTemplateDto>.Ok(EvaluationMapping.ToDto(template, assignments, history), "Đã lưu mẫu phiếu");
    }, cancellationToken);
}

public sealed class ChangeEvaluationTemplateStatusHandler(IEvaluationTemplateRepository repository, TimeProvider clock)
    : IRequestHandler<ChangeEvaluationTemplateStatusCommand, EvaluationResult<EvaluationTemplateDto>>
{
    public Task<EvaluationResult<EvaluationTemplateDto>> Handle(ChangeEvaluationTemplateStatusCommand request, CancellationToken cancellationToken) =>
        repository.WithTemplateLockAsync(request.Id, async () =>
    {
        var template = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (template is null)
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.NotFoundMessage);

        EvaluationTemplateRules.TryParseStatus(request.Status, out var status);
        if (!EvaluationTemplateRules.CanTransition(template.Status, status))
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, EvaluationMapping.CannotTransitionMessage);
        if (status == EvaluationTemplateStatus.Draft && template.Status != status && template.IsVersionLocked)
            return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, EvaluationMapping.AssignedKeepValidMessage);
        if (status != EvaluationTemplateStatus.Draft)
        {
            var errors = EvaluationTemplateRules.Check(template, requireComplete: true,
                requireScale: status == EvaluationTemplateStatus.Active && template.Status != status);
            if (errors.Count > 0)
                return EvaluationResult<EvaluationTemplateDto>.Fail(EvaluationResultStatus.Invalid, "Mẫu phiếu chưa hợp lệ", errors);
        }

        if (template.Status != status)
        {
            repository.AddStatusChange(EvaluationMapping.StatusChange(template.Id, template.Status, status, request.ActorId, clock));
            template.Status = status;
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            await repository.UpdateAsync(template, null, cancellationToken);
        }
        var assignments = await repository.GetAssignmentsOfTemplateAsync(template.Id, cancellationToken);
        var history = await repository.GetAssignmentHistoryAsync(template.Id, cancellationToken);
        return EvaluationResult<EvaluationTemplateDto>.Ok(EvaluationMapping.ToDto(template, assignments, history), "Đã đổi trạng thái mẫu phiếu");
    }, cancellationToken);
}

public sealed class DeleteEvaluationTemplateHandler(IEvaluationTemplateRepository repository)
    : IRequestHandler<DeleteEvaluationTemplateCommand, EvaluationResult<bool>>
{
    public const string AssignedMessage = "Chỉ được xóa mẫu Nháp chưa từng gán và chưa bị khóa.";

    public Task<EvaluationResult<bool>> Handle(DeleteEvaluationTemplateCommand request, CancellationToken cancellationToken) =>
        repository.WithTemplateLockAsync(request.Id, async () =>
    {
        var template = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (template is null) return EvaluationResult<bool>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.NotFoundMessage);

        if (template.Status != EvaluationTemplateStatus.Draft || template.IsVersionLocked)
            return EvaluationResult<bool>.Fail(EvaluationResultStatus.Conflict, AssignedMessage);

        await repository.DeleteAsync(template, cancellationToken);
        return EvaluationResult<bool>.Ok(true, "Đã xóa mẫu phiếu");
    }, cancellationToken);
}

public sealed class GetEvaluationAssignmentsHandler(IEvaluationTemplateRepository repository)
    : IRequestHandler<GetEvaluationAssignmentsQuery, ApiResponse<IReadOnlyList<EvaluationAssignmentDto>>>
{
    public async Task<ApiResponse<IReadOnlyList<EvaluationAssignmentDto>>> Handle(GetEvaluationAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var roundId = request.RoundId is null ? null : EvaluationTemplateRules.NormalizeRoundId(request.RoundId);
        var assignments = await repository.GetAssignmentsAsync(roundId, cancellationToken);
        return ApiResponse<IReadOnlyList<EvaluationAssignmentDto>>.Ok(assignments
            .OrderBy(a => a.RoundId, StringComparer.Ordinal).ThenBy(a => a.Role)
            .Select(a => EvaluationMapping.ToDto(a, a.Template?.Name ?? string.Empty)).ToList());
    }
}

public sealed class AssignEvaluationTemplateHandler(IEvaluationTemplateRepository repository, TimeProvider clock)
    : IRequestHandler<AssignEvaluationTemplateCommand, EvaluationResult<EvaluationAssignmentDto>>
{
    public Task<EvaluationResult<EvaluationAssignmentDto>> Handle(AssignEvaluationTemplateCommand request, CancellationToken cancellationToken)
    {
        EvaluationTemplateRules.TryParseRole(request.Role, out var role);
        request = request with { RoundId = EvaluationTemplateRules.NormalizeRoundId(request.RoundId) };
        return repository.WithAssignmentLockAsync(request.RoundId, role, request.TemplateId, async () =>
        {
            if (!await repository.RoundExistsAsync(request.RoundId, cancellationToken))
                return EvaluationResult<EvaluationAssignmentDto>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.RoundNotFoundMessage);
            if (await repository.IsRoundFinishedAsync(request.RoundId, cancellationToken))
                return EvaluationResult<EvaluationAssignmentDto>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.FinishedRoundAssignmentMessage);
            var template = await repository.GetByIdAsync(request.TemplateId, cancellationToken);
            if (template is null)
                return EvaluationResult<EvaluationAssignmentDto>.Fail(EvaluationResultStatus.NotFound, EvaluationMapping.NotFoundMessage);
            // Gửi lại đúng gán đang có là thành công, kể cả khi mẫu đã Đóng sau đó (PDR-028).
            var assignment = await repository.GetAssignmentAsync(request.RoundId, role, cancellationToken);
            if (assignment?.TemplateId == template.Id)
                return EvaluationResult<EvaluationAssignmentDto>.Ok(EvaluationMapping.ToDto(assignment, template.Name), "Đã gán mẫu phiếu");
            if (template.Status != EvaluationTemplateStatus.Active)
                return EvaluationResult<EvaluationAssignmentDto>.Fail(EvaluationResultStatus.Invalid, "Chỉ gán được mẫu phiếu đang dùng.");
            if (template.MaxScore != EvaluationTemplateRules.UsableScore)
                return EvaluationResult<EvaluationAssignmentDto>.Fail(EvaluationResultStatus.Invalid, EvaluationTemplateRules.UsableScoreMessage);
            // PDR-026: từ phiếu điểm đầu tiên dùng mẫu của vai trò này trong đợt, khóa phiên bản đang dùng.
            if (assignment is not null && await repository.HasScoreSheetsAsync(request.RoundId, role, cancellationToken))
                return EvaluationResult<EvaluationAssignmentDto>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.ScoredAssignmentMessage);
            var now = clock.GetUtcNow().UtcDateTime;
            if (assignment is null)
            {
                assignment = new EvaluationTemplateAssignment { RoundId = request.RoundId, Role = role, TemplateId = template.Id, CreatedAt = now };
            }
            else
            {
                assignment.TemplateId = template.Id;
                assignment.UpdatedAt = now;
            }
            await repository.SaveAssignmentAsync(assignment, now, cancellationToken);
            return EvaluationResult<EvaluationAssignmentDto>.Ok(EvaluationMapping.ToDto(assignment, template.Name), "Đã gán mẫu phiếu");
        }, cancellationToken);
    }
}

public sealed class UnassignEvaluationTemplateHandler(IEvaluationTemplateRepository repository, TimeProvider clock)
    : IRequestHandler<UnassignEvaluationTemplateCommand, EvaluationResult<bool>>
{
    public Task<EvaluationResult<bool>> Handle(UnassignEvaluationTemplateCommand request, CancellationToken cancellationToken)
    {
        EvaluationTemplateRules.TryParseRole(request.Role, out var role);
        request = request with { RoundId = EvaluationTemplateRules.NormalizeRoundId(request.RoundId) };
        return repository.WithAssignmentLockAsync(request.RoundId, role, null, async () =>
        {
            if (await repository.IsRoundFinishedAsync(request.RoundId, cancellationToken))
                return EvaluationResult<bool>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.FinishedRoundAssignmentMessage);
            var assignment = await repository.GetAssignmentAsync(request.RoundId, role, cancellationToken);
            if (assignment is null)
                return EvaluationResult<bool>.Fail(EvaluationResultStatus.NotFound, "Vai trò này chưa được gán mẫu phiếu.");
            if (await repository.HasScoreSheetsAsync(request.RoundId, role, cancellationToken))
                return EvaluationResult<bool>.Fail(EvaluationResultStatus.Conflict, EvaluationMapping.ScoredAssignmentMessage);
            await repository.DeleteAssignmentAsync(assignment, clock.GetUtcNow().UtcDateTime, cancellationToken);
            return EvaluationResult<bool>.Ok(true, "Đã gỡ gán mẫu phiếu");
        }, cancellationToken);
    }
}
