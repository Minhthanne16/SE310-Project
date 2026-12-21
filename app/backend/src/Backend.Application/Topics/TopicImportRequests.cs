using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Backend.Application.Topics;

// PDR-092: GV nhập nhiều đề tài từ tệp Excel mẫu. Frontend đọc tệp thành các dòng; máy chủ kiểm tra
// từng dòng (nội dung, MSSV có trong đợt, quy tắc giữ chỗ) rồi gửi từng dòng hợp lệ như "Thêm đề tài".
public class TopicImportRowDto
{
    // Số dòng trong Excel để báo lỗi đúng chỗ.
    public int Row { get; set; }
    public string? Title { get; set; }
    public string? Field { get; set; }
    public string? Description { get; set; }
    public string? Requirements { get; set; }
    public List<string>? StudentCodes { get; set; }
}

public class TopicImportDto
{
    public Guid RoundId { get; set; }
    public List<TopicImportRowDto> Rows { get; set; } = [];
}

public class TopicImportRowResultDto
{
    public int Row { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<TopicPersonDto> Students { get; set; } = [];
    // Có lỗi thì dòng bị bỏ qua, không gửi.
    public List<string> Errors { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
}

public class TopicImportResultDto
{
    public List<TopicImportRowResultDto> Items { get; set; } = [];
    // Số đề tài đã gửi; 0 khi chỉ xem trước.
    public int Created { get; set; }
}

public record ImportTopicsCommand(Guid LecturerId, TopicImportDto Import, bool DryRun) : IRequest<TopicResult<TopicImportResultDto>>;

public sealed class ImportTopicsValidator : AbstractValidator<ImportTopicsCommand>
{
    public const int MaxRows = 200;

    public ImportTopicsValidator()
    {
        RuleFor(x => x.Import.Rows).NotEmpty().WithMessage("Tệp không có dòng đề tài nào.")
            .Must(rows => rows.Count <= MaxRows).WithMessage($"Mỗi lần nhập tối đa {MaxRows} đề tài.");
        RuleForEach(x => x.Import.Rows).Must(r => r.StudentCodes is null || r.StudentCodes.Count <= 10)
            .WithMessage("Mỗi đề tài ghi tối đa 10 mã sinh viên.");
    }
}

public sealed class ImportTopicsHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups,
    ISender sender, TimeProvider clock) : IRequestHandler<ImportTopicsCommand, TopicResult<TopicImportResultDto>>
{
    private static readonly TopicInputValidator ContentValidator = new();

    public async Task<TopicResult<TopicImportResultDto>> Handle(ImportTopicsCommand request, CancellationToken cancellationToken)
    {
        var round = await rounds.GetByIdAsync(request.Import.RoundId, cancellationToken);
        if (round is null || round.Status == RoundStatus.Draft)
            return Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (!TopicMapping.IsLecturerOf(round, request.LecturerId))
            return Fail(TopicResultStatus.Forbidden, TopicRules.NotRoundLecturerMessage);
        var today = RoundRules.TodayVietnam(clock);
        if (TopicRules.SubmitBlocker(round, today) is { } blocker)
            return Fail(TopicResultStatus.Conflict, blocker);

        var codes = request.Import.Rows.SelectMany(r => r.StudentCodes ?? []).Select(c => c.Trim()).Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var students = (await rounds.GetActiveUsersByCodesOrEmailsAsync(UserRole.Student, codes, cancellationToken))
            .Where(u => TopicMapping.IsStudentOf(round, u.Id))
            .ToDictionary(u => u.UserCode, StringComparer.OrdinalIgnoreCase);
        var maxGroupSize = RoundRules.EffectiveMaxGroupSize(round.MaxGroupSize);
        var repeated = request.Import.Rows.SelectMany(r => (r.StudentCodes ?? []).Select(c => c.Trim()).Where(c => c.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(c => c, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var result = new TopicImportResultDto();
        var valid = new List<(TopicImportRowResultDto Item, TopicInputDto Input)>();
        foreach (var row in request.Import.Rows)
        {
            var input = new TopicInputDto
            {
                RoundId = round.Id, Title = row.Title ?? string.Empty, Field = row.Field ?? string.Empty,
                Description = row.Description ?? string.Empty, Requirements = row.Requirements
            };
            var item = new TopicImportRowResultDto { Row = row.Row, Title = TopicRules.Clean(row.Title) };
            item.Errors.AddRange((await ContentValidator.ValidateAsync(input, cancellationToken)).Errors.Select(e => e.ErrorMessage));
            var rowCodes = (row.StudentCodes ?? []).Select(c => c.Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var code in rowCodes)
            {
                if (students.TryGetValue(code, out var student))
                {
                    item.Students.Add(new TopicPersonDto { Id = student.Id, Code = student.UserCode, Name = student.FullName });
                    if (repeated.Contains(code))
                        item.Warnings.Add($"MSSV {code} có ở nhiều dòng; sinh viên xác nhận đề tài nào trước thì giữ chỗ ở đề tài đó.");
                }
                else
                    item.Errors.Add($"MSSV {code} không có trong danh sách sinh viên của đợt.");
            }
            if (rowCodes.Count > maxGroupSize)
                item.Errors.Add($"Mỗi nhóm có tối đa {maxGroupSize} sinh viên.");
            if (item.Errors.Count == 0 && item.Students.Count > 0)
            {
                var plan = await ReservationPlanner.PlanAsync(round, null, item.Students.Select(s => s.Id).ToList(), today, topics, groups, cancellationToken);
                if (plan.FailMessage is { } message) item.Errors.Add(message);
                item.Warnings.AddRange(plan.Warnings);
            }
            input.ReservedStudentIds = item.Students.Select(s => s.Id).ToList();
            result.Items.Add(item);
            if (item.Errors.Count == 0) valid.Add((item, input));
        }

        if (request.DryRun) return TopicResult<TopicImportResultDto>.Ok(result, "Đã kiểm tra tệp");
        foreach (var (item, input) in valid)
        {
            var created = await sender.Send(new CreateTopicCommand(request.LecturerId, input), cancellationToken);
            if (created.Status == TopicResultStatus.Created) result.Created++;
            else item.Errors.Add(created.Response.Message);
        }
        return TopicResult<TopicImportResultDto>.Ok(result, $"Đã gửi {result.Created} đề tài");
    }

    private static TopicResult<TopicImportResultDto> Fail(TopicResultStatus status, string message) =>
        TopicResult<TopicImportResultDto>.Fail(status, message);
}
