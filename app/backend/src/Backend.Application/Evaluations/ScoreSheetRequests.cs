using Backend.Application.Reviewers;
using Backend.Application.Rounds;
using Backend.Application.Scores;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Backend.Application.Evaluations;

// Bảng phiếu điểm của một đề tài theo góc nhìn người xem (P07-S01).
public record GetScoreBoardQuery(Guid ViewerId, UserRole ViewerRole, Guid TopicId) : IRequest<TopicResult<ScoreBoardDto>>;

// Nhập hoặc sửa phiếu của một Sinh viên theo một vai trò chấm. Trả bảng phiếu mới.
public record SaveScoreSheetCommand(Guid ViewerId, Guid TopicId, Guid StudentId, string Role, ScoreSheetInputDto Input)
    : IRequest<TopicResult<ScoreBoardDto>>;

public sealed class SaveScoreSheetValidator : AbstractValidator<SaveScoreSheetCommand>
{
    public const int MaxItems = 2500;

    public SaveScoreSheetValidator()
    {
        RuleFor(x => x.Role).Must(r => ScoreSheetPolicy.TryParseRole(r, out _))
            .WithMessage("Vai trò chấm phải là Supervisor, Reviewer, Chair hoặc Secretary.");
        RuleFor(x => x.Input).NotNull().WithMessage("Thiếu nội dung phiếu.");
        When(x => x.Input is not null, () =>
        {
            RuleFor(x => x.Input.Version).GreaterThan(0).When(x => x.Input.Version is not null).WithMessage("Phiên bản phiếu không hợp lệ.");
            RuleFor(x => x.Input.Items).NotNull().WithMessage("Thiếu điểm hạng mục.")
                .Must(i => i is null || i.Count <= MaxItems).WithMessage("Quá nhiều hạng mục.");
            RuleForEach(x => x.Input.Items).NotNull().WithMessage("Hạng mục không hợp lệ.");
        });
    }
}

// Quyền và điều kiện nhập phiếu (ROLES, PDR-022/023/024/035/049/050/066). Hàm thuần.
public static class ScoreSheetPolicy
{
    public const string NotScoringYetMessage = "Đề tài chưa vào giai đoạn chấm điểm.";
    public const string ConfirmedMessage = "Giáo vụ đã xác nhận kết quả; phiếu không sửa được.";
    public const string PublishedMessage = "Kết quả đã công bố; phiếu không sửa được.";
    public const string IneligibleMessage = "Đề tài không đủ điều kiện công bố; phiếu không sửa được.";
    public const string NoCouncilMessage = "Đề tài chưa có lịch bảo vệ đã công bố.";
    public const string ChairOnlyEditsDeviationMessage =
        "Thư ký nhập điểm CTHĐ và TKHĐ. Chủ tịch chỉ sửa phiếu hội đồng khi điểm hội đồng lệch (PDR-066).";
    public const string NotYourRoleMessage = "Bạn không được phân công chấm vai trò này của đề tài.";
    public const string NotMemberMessage = "Sinh viên không thuộc nhóm của đề tài.";
    public const string VersionConflictMessage = "Phiếu vừa được người khác lưu. Tải lại để xem điểm mới rồi sửa tiếp.";
    public const string AlreadyExistsMessage = "Phiếu này đã có. Tải lại để sửa phiếu đã lưu.";
    public const string TemplateChangedMessage = "Mẫu phiếu của đợt vừa đổi. Tải lại phiếu.";
    public const string CouncilChangedMessage = "Hội đồng hoặc lịch bảo vệ vừa thay đổi. Tải lại phiếu.";
    public const string StudentForbiddenMessage = "Sinh viên chỉ xem điểm sau khi Giáo vụ công bố kết quả.";
    public const string NotFoundMessage = "Không tìm thấy đề tài.";

    public static readonly ScoreRole[] Roles = [ScoreRole.Supervisor, ScoreRole.Reviewer, ScoreRole.Chair, ScoreRole.Secretary];

    public static bool TryParseRole(string? value, out ScoreRole role)
    {
        role = default;
        return !string.IsNullOrEmpty(value) && value.All(char.IsAsciiLetter)
            && Enum.TryParse(value, ignoreCase: false, out role) && Enum.IsDefined(role);
    }

    public static string TemplateMissingMessage(GradingRole role) => role switch
    {
        GradingRole.Supervisor => "Đợt chưa gán mẫu phiếu Hướng dẫn; liên hệ Giáo vụ.",
        GradingRole.Reviewer => "Đợt chưa gán mẫu phiếu Phản biện; liên hệ Giáo vụ.",
        _ => "Đợt chưa gán mẫu phiếu Hội đồng; liên hệ Giáo vụ."
    };

    // Chỉ nhập/sửa khi đề tài đang thực hiện hoặc đang chấm; xác nhận, công bố, kết thúc thì khóa (PDR-049).
    public static string? TopicBlocker(TopicStatus effective) => effective switch
    {
        TopicStatus.InProgress or TopicStatus.Grading or TopicStatus.Graded or TopicStatus.Deviation => null,
        TopicStatus.Confirmed => ConfirmedMessage,
        TopicStatus.Completed => PublishedMessage,
        TopicStatus.Ineligible => IneligibleMessage,
        _ => NotScoringYetMessage
    };

    // Người xem có được thấy phiếu không: Giáo vụ, GVHD, GVPB hiện tại, Chủ tịch/Thư ký của hội đồng đã công bố.
    public static bool CanView(ScoreContext ctx, Guid viewerId, UserRole viewerRole) =>
        viewerRole == UserRole.AcademicAffairs
        || (viewerRole == UserRole.Lecturer && (ctx.Topic.SupervisorId == viewerId || ctx.Topic.ReviewerId == viewerId
            || ctx.Council?.ChairId == viewerId || ctx.Council?.SecretaryId == viewerId));

    public static Guid? GraderOf(ScoreContext ctx, ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => ctx.Topic.SupervisorId,
        ScoreRole.Reviewer => ctx.Topic.ReviewerId,
        ScoreRole.Chair => ctx.Council?.ChairId,
        _ => ctx.Council?.SecretaryId
    };

    public static ScoreSet Scores(ScoreContext ctx, Guid studentId)
    {
        decimal? Of(ScoreRole role) => ctx.Sheets.FirstOrDefault(s => s.StudentId == studentId && s.Role == role)?.Score;
        return new ScoreSet(Of(ScoreRole.Chair), Of(ScoreRole.Secretary), Of(ScoreRole.Supervisor), Of(ScoreRole.Reviewer));
    }

    // Người xem có giữ vai trò chấm này của đề tài không (Thư ký và Chủ tịch đều liên quan tới cả hai phiếu hội đồng).
    public static bool Holds(ScoreContext ctx, Guid viewerId, ScoreRole role) => role switch
    {
        ScoreRole.Supervisor => ctx.Topic.SupervisorId == viewerId,
        ScoreRole.Reviewer => ctx.Topic.ReviewerId == viewerId,
        _ => ctx.Council is { } c && (c.SecretaryId == viewerId || c.ChairId == viewerId)
    };

    // Lý do người xem (đang giữ vai trò) chưa lưu được phiếu; null = lưu được.
    public static string? SaveBlocker(ScoreContext ctx, Guid viewerId, Guid studentId, ScoreRole role, DateOnly today)
    {
        if (!Holds(ctx, viewerId, role)) return NotYourRoleMessage;
        if (TopicBlocker(TopicRules.Effective(ctx.Topic, ctx.Round, today)) is { } topicBlocker) return topicBlocker;
        var templateRole = ScoreRules.TemplateRole(role);
        var sheet = ctx.Sheets.FirstOrDefault(s => s.StudentId == studentId && s.Role == role);
        if (sheet is null && !ctx.AssignedTemplates.ContainsKey(templateRole)) return TemplateMissingMessage(templateRole);
        if (role == ScoreRole.Reviewer && ReviewerRules.ScoreBlocker(ctx.Topic, viewerId, ctx.HasFinal) is { } reviewerBlocker)
            return reviewerBlocker;
        if (role is ScoreRole.Chair or ScoreRole.Secretary && ctx.Council!.ChairId == viewerId)
        {
            var deviated = ScoreRules.Deviations(Scores(ctx, studentId), ctx.Round.GradingConfig);
            if (sheet is null || !deviated.Any(r => r is ScoreRole.Chair or ScoreRole.Secretary)) return ChairOnlyEditsDeviationMessage;
        }
        return null;
    }
}

internal static class ScoreBoardBuilder
{
    public static ScoreBoardDto Build(ScoreContext ctx, Guid viewerId, bool staff, DateOnly today)
    {
        var effective = TopicRules.Effective(ctx.Topic, ctx.Round, today);
        var board = new ScoreBoardDto
        {
            TopicId = ctx.Topic.Id,
            TopicCode = ctx.Topic.Code,
            TopicStatus = TopicRules.Label(effective),
            LockedReason = ScoreSheetPolicy.TopicBlocker(effective),
            Grading = new GradingWeightsDto
            {
                Chair = ctx.Round.GradingConfig.WeightChair, Secretary = ctx.Round.GradingConfig.WeightSecretary,
                Supervisor = ctx.Round.GradingConfig.WeightSupervisor, Reviewer = ctx.Round.GradingConfig.WeightReviewer,
                DeviationThreshold = ctx.Round.GradingConfig.DeviationThreshold
            },
            Council = ctx.Council is { } c
                ? new ScoreCouncilDto { Id = c.Id, Name = c.Name, Chair = Person(ctx, c.ChairId), Secretary = Person(ctx, c.SecretaryId) }
                : null
        };
        var templateIds = new HashSet<Guid>();
        foreach (var student in ctx.Students)
        {
            board.Students.Add(new ScoreStudentDto
            {
                Id = student.Id,
                Code = student.UserCode,
                Name = student.FullName,
                DeviatedRoles = ScoreRules.Deviations(ScoreSheetPolicy.Scores(ctx, student.Id), ctx.Round.GradingConfig)
                    .Select(r => r.ToString()).ToList()
            });
            foreach (var role in ScoreSheetPolicy.Roles)
            {
                var sheet = ctx.Sheets.FirstOrDefault(s => s.StudentId == student.Id && s.Role == role);
                var templateId = sheet?.TemplateId
                    ?? (ctx.AssignedTemplates.TryGetValue(ScoreRules.TemplateRole(role), out var assigned) ? assigned.Id : null);
                if (templateId is { } id) templateIds.Add(id);
                var holds = !staff && ScoreSheetPolicy.Holds(ctx, viewerId, role);
                var blocker = holds ? ScoreSheetPolicy.SaveBlocker(ctx, viewerId, student.Id, role, today) : null;
                board.Entries.Add(new ScoreEntryDto
                {
                    StudentId = student.Id,
                    Role = role.ToString(),
                    Grader = ScoreSheetPolicy.GraderOf(ctx, role) is { } grader ? Person(ctx, grader) : null,
                    TemplateId = templateId,
                    CanSave = holds && blocker is null,
                    Blocker = blocker,
                    Sheet = sheet is null ? null : Sheet(ctx, sheet)
                });
            }
        }
        foreach (var id in templateIds)
            if (ctx.Templates.TryGetValue(id, out var template)) board.Templates.Add(Template(template));
        return board;
    }

    private static ScorePersonDto Person(ScoreContext ctx, Guid id) =>
        ctx.Users.TryGetValue(id, out var user)
            ? new ScorePersonDto { Id = id, Code = user.UserCode, Name = user.FullName }
            : new ScorePersonDto { Id = id };

    private static ScoreTemplateDto Template(EvaluationTemplate template) => new()
    {
        Id = template.Id,
        Name = template.Name,
        MaxScore = template.MaxScore,
        Criteria = template.Criteria.OrderBy(c => c.SortOrder).Select(c => new ScoreCriterionDto
        {
            Id = c.Id,
            Name = c.Name,
            Description = c.Description,
            MaxScore = c.MaxScore,
            Items = c.SubCriteria.OrderBy(s => s.SortOrder)
                .Select(s => new ScoreItemDefinitionDto { Id = s.Id, Name = s.Name, MaxScore = s.MaxScore }).ToList()
        }).ToList()
    };

    private static ScoreSheetDto Sheet(ScoreContext ctx, ScoreSheet sheet) => new()
    {
        Id = sheet.Id,
        Version = sheet.Version,
        TemplateId = sheet.TemplateId,
        TemplateName = ctx.Templates.TryGetValue(sheet.TemplateId, out var t) ? t.Name : string.Empty,
        Total = sheet.Total,
        MaxScore = sheet.MaxScore,
        Score = decimal.Round(sheet.Score, 2, MidpointRounding.AwayFromZero),
        Grader = Person(ctx, sheet.GraderId),
        EnteredBy = Person(ctx, sheet.EnteredById),
        CreatedAt = sheet.CreatedAt,
        UpdatedAt = sheet.UpdatedAt,
        Items = sheet.Items.Select(i => new ScoreItemValueDto { ItemId = i.SubCriterionId, Score = i.Score }).ToList(),
        History = ctx.Logs.Where(l => l.SheetId == sheet.Id).OrderByDescending(l => l.CreatedAt).Select(l => new ScoreLogDto
        {
            At = l.CreatedAt,
            Actor = Person(ctx, l.ActorUserId),
            Action = l.Action,
            PreviousScore = l.PreviousScore is { } p ? decimal.Round(p, 2, MidpointRounding.AwayFromZero) : null,
            NewScore = decimal.Round(l.NewScore, 2, MidpointRounding.AwayFromZero),
            Detail = l.Detail
        }).ToList()
    };
}

public sealed class GetScoreBoardHandler(IScoreSheetRepository repository, TimeProvider clock)
    : IRequestHandler<GetScoreBoardQuery, TopicResult<ScoreBoardDto>>
{
    public async Task<TopicResult<ScoreBoardDto>> Handle(GetScoreBoardQuery request, CancellationToken cancellationToken)
    {
        if (request.ViewerRole == UserRole.Student)
            return TopicResult<ScoreBoardDto>.Fail(TopicResultStatus.Forbidden, ScoreSheetPolicy.StudentForbiddenMessage);
        var ctx = await repository.LoadAsync(request.TopicId, cancellationToken);
        // GV không liên quan nhận 404 như các màn đề tài khác (PDR-062 mục 6).
        if (ctx is null || !ScoreSheetPolicy.CanView(ctx, request.ViewerId, request.ViewerRole))
            return TopicResult<ScoreBoardDto>.Fail(TopicResultStatus.NotFound, ScoreSheetPolicy.NotFoundMessage);
        var staff = request.ViewerRole == UserRole.AcademicAffairs;
        return TopicResult<ScoreBoardDto>.Ok(ScoreBoardBuilder.Build(ctx, request.ViewerId, staff, RoundRules.TodayVietnam(clock)));
    }
}

public sealed class SaveScoreSheetHandler(IScoreSheetRepository repository, TimeProvider clock)
    : IRequestHandler<SaveScoreSheetCommand, TopicResult<ScoreBoardDto>>
{
    private const int MaxDetailLength = 8000;

    public async Task<TopicResult<ScoreBoardDto>> Handle(SaveScoreSheetCommand request, CancellationToken cancellationToken)
    {
        ScoreSheetPolicy.TryParseRole(request.Role, out var role);
        var ctx = await repository.LoadAsync(request.TopicId, cancellationToken);
        if (ctx is null || !ScoreSheetPolicy.CanView(ctx, request.ViewerId, UserRole.Lecturer))
            return Fail(TopicResultStatus.NotFound, ScoreSheetPolicy.NotFoundMessage);
        if (ctx.Students.All(s => s.Id != request.StudentId))
            return Fail(TopicResultStatus.NotFound, ScoreSheetPolicy.NotMemberMessage);

        var today = RoundRules.TodayVietnam(clock);
        if (ScoreSheetPolicy.SaveBlocker(ctx, request.ViewerId, request.StudentId, role, today) is { } blocker)
        {
            var status = blocker switch
            {
                ScoreSheetPolicy.NotYourRoleMessage or ScoreSheetPolicy.ChairOnlyEditsDeviationMessage or ReviewerRules.NotReviewerMessage
                    => TopicResultStatus.Forbidden,
                _ => TopicResultStatus.Conflict
            };
            return Fail(status, blocker);
        }

        var existing = ctx.Sheets.FirstOrDefault(s => s.StudentId == request.StudentId && s.Role == role);
        if (existing is null && request.Input.Version is not null)
            return Fail(TopicResultStatus.Conflict, ScoreSheetPolicy.VersionConflictMessage);
        if (existing is not null && request.Input.Version is null)
            return Fail(TopicResultStatus.Conflict, ScoreSheetPolicy.AlreadyExistsMessage);
        if (existing is not null && existing.Version != request.Input.Version)
            return Fail(TopicResultStatus.Conflict, ScoreSheetPolicy.VersionConflictMessage);

        // Phiếu đã có giữ đúng phiên bản mẫu đã dùng (PDR-026); phiếu mới dùng mẫu đang gán.
        var template = existing is not null ? ctx.Templates[existing.TemplateId] : ctx.AssignedTemplates[ScoreRules.TemplateRole(role)];
        var evaluation = ScoreRules.Evaluate(template, request.Input.Items.Select(i => new ScoreInput(i.ItemId, i.Score)).ToList());
        if (evaluation.Errors.Count > 0)
            return new(TopicResultStatus.Invalid, Common.ApiResponse<ScoreBoardDto>.Fail("Phiếu chưa hoàn tất", evaluation.Errors));

        var now = clock.GetUtcNow().UtcDateTime;
        string? rejection = null;
        var grader = ScoreSheetPolicy.GraderOf(ctx, role)!.Value;
        var chairEditing = role is ScoreRole.Chair or ScoreRole.Secretary && ctx.Council!.ChairId == request.ViewerId;
        var write = new ScoreSheetWrite(
            ctx.Topic.Id, request.StudentId, role, request.ViewerId, grader,
            role is ScoreRole.Chair or ScoreRole.Secretary ? ctx.Council!.Id : null,
            chairEditing, ctx.Round.Id.ToString(), template.Id, existing?.Version,
            evaluation.Total, template.MaxScore, evaluation.Score, existing?.Score,
            evaluation.Items.Select(i => new ScoreSheetItem { SubCriterionId = i.ItemId, Score = i.Score!.Value }).ToList(),
            existing is null ? null : ChangeDetail(template, existing, evaluation.Items),
            now,
            (current, saved) =>
            {
                var result = ScoreFollowUps.Build(ctx, request.ViewerId, request.StudentId, role, evaluation.Score, current, saved, now);
                rejection = result.Rejection;
                return result;
            });

        var outcome = await repository.SaveAsync(write, cancellationToken);
        if (outcome != ScoreWriteOutcome.Saved)
        {
            return outcome switch
            {
                ScoreWriteOutcome.NotAssigned => Fail(TopicResultStatus.Forbidden, ScoreSheetPolicy.NotYourRoleMessage),
                ScoreWriteOutcome.TopicLocked => Fail(TopicResultStatus.Conflict, await LockedMessageAsync(request.TopicId, today, cancellationToken)),
                ScoreWriteOutcome.CouncilChanged => Fail(TopicResultStatus.Conflict, ScoreSheetPolicy.CouncilChangedMessage),
                ScoreWriteOutcome.TemplateChanged => Fail(TopicResultStatus.Conflict, ScoreSheetPolicy.TemplateChangedMessage),
                ScoreWriteOutcome.Rejected => Fail(TopicResultStatus.Conflict, rejection!),
                _ => Fail(TopicResultStatus.Conflict, ScoreSheetPolicy.VersionConflictMessage)
            };
        }

        var fresh = await repository.LoadAsync(request.TopicId, cancellationToken);
        return TopicResult<ScoreBoardDto>.Ok(ScoreBoardBuilder.Build(fresh!, request.ViewerId, staff: false, today),
            existing is null ? "Đã lưu phiếu chấm" : "Đã cập nhật phiếu chấm");
    }

    private async Task<string> LockedMessageAsync(Guid topicId, DateOnly today, CancellationToken cancellationToken)
    {
        var ctx = await repository.LoadAsync(topicId, cancellationToken);
        return ctx is null ? ScoreSheetPolicy.NotFoundMessage
            : ScoreSheetPolicy.TopicBlocker(TopicRules.Effective(ctx.Topic, ctx.Round, today)) ?? ScoreSheetPolicy.VersionConflictMessage;
    }

    // "Tên hạng mục: cũ → mới" cho mọi hạng mục đổi điểm.
    private static string? ChangeDetail(EvaluationTemplate template, ScoreSheet existing, IReadOnlyList<ScoreInput> items)
    {
        var names = template.Criteria.SelectMany(c => c.SubCriteria).ToDictionary(s => s.Id, s => s.Name);
        var before = existing.Items.ToDictionary(i => i.SubCriterionId, i => i.Score);
        var changes = items
            .Where(i => !before.TryGetValue(i.ItemId, out var old) || old != i.Score)
            .Select(i => $"{names.GetValueOrDefault(i.ItemId, "?")}: "
                + (before.TryGetValue(i.ItemId, out var old) ? ScoreRules.Format(old) : "—") + " → " + ScoreRules.Format(i.Score!.Value))
            .ToList();
        if (changes.Count == 0) return "Lưu lại, không đổi điểm";
        var detail = string.Join("; ", changes);
        return detail.Length <= MaxDetailLength ? detail : detail[..(MaxDetailLength - 1)] + "…";
    }

    private static TopicResult<ScoreBoardDto> Fail(TopicResultStatus status, string message) => TopicResult<ScoreBoardDto>.Fail(status, message);
}
