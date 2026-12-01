using Backend.Application.Common;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Backend.Application.Evaluations;

// Xác nhận, hủy xác nhận, công bố kết quả theo cả nhóm đề tài và nhắc lệch điểm (P07-S03; PDR-005/049/066).
// Điều kiện luôn tính lại từ phiếu điểm ở máy chủ; repository kiểm lại trong transaction.
public record ConfirmResultsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds) : IRequest<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>;
public record PublishResultsCommand(Guid ActorId, IReadOnlyList<Guid>? TopicIds) : IRequest<ApiResponse<IReadOnlyList<ResultOutcomeDto>>>;
public record UnconfirmResultCommand(Guid ActorId, Guid TopicId, string? Reason) : IRequest<TopicResult<ResultOutcomeDto>>;
public record RemindDeviationCommand(Guid ActorId, Guid TopicId, string? Message) : IRequest<TopicResult<ResultOutcomeDto>>;
public record GetMyResultQuery(Guid StudentId, Guid TopicId) : IRequest<TopicResult<MyResultDto>>;

public static class ResultPolicy
{
    public const int MaxBatch = 200;
    public const int MaxReasonLength = 800;
    // Thông báo lưu tối đa 2000 ký tự, chừa chỗ cho dòng tiêu đề.
    public const int MaxMessageLength = 1800;

    public const string UnexpectedErrorMessage =
        "Bỏ qua: Lỗi hệ thống khi xử lý đề tài này. Tải lại để kiểm tra trạng thái rồi thử lại.";
    // Mỗi người nhận tối đa một lần cho mỗi đề tài và ngày Việt Nam.
    public const string AlreadyRemindedMessage =
        "Đã nhắc hôm nay. Mỗi người chỉ được nhắc lệch điểm một lần mỗi ngày cho một đề tài.";

    public static string ReminderKey(Guid topicId) => $"deviation:{topicId:N}";

    public const string DefaultReminder =
        "Đề tài có điểm thành phần lệch so với Điểm khóa luận. Nhờ thầy/cô xem lại phiếu và chỉnh nếu cần trước khi Giáo vụ xác nhận kết quả.";
}

public sealed class ConfirmResultsValidator : AbstractValidator<ConfirmResultsCommand>
{
    public ConfirmResultsValidator() => RuleFor(x => x.TopicIds)
        .Must(ids => ids is { Count: > 0 and <= ResultPolicy.MaxBatch })
        .WithMessage($"Chọn từ 1 đến {ResultPolicy.MaxBatch} đề tài.");
}

public sealed class PublishResultsValidator : AbstractValidator<PublishResultsCommand>
{
    public PublishResultsValidator() => RuleFor(x => x.TopicIds)
        .Must(ids => ids is { Count: > 0 and <= ResultPolicy.MaxBatch })
        .WithMessage($"Chọn từ 1 đến {ResultPolicy.MaxBatch} đề tài.");
}

public sealed class UnconfirmResultValidator : AbstractValidator<UnconfirmResultCommand>
{
    public UnconfirmResultValidator() => RuleFor(x => x.Reason)
        .Must(r => !string.IsNullOrWhiteSpace(r) && r.Trim().Length <= ResultPolicy.MaxReasonLength)
        .WithMessage($"Nhập lý do (tối đa {ResultPolicy.MaxReasonLength} ký tự).");
}

public sealed class RemindDeviationValidator : AbstractValidator<RemindDeviationCommand>
{
    public RemindDeviationValidator() => RuleFor(x => x.Message)
        .Must(m => m is null || m.Trim().Length <= ResultPolicy.MaxMessageLength)
        .WithMessage($"Nội dung tối đa {ResultPolicy.MaxMessageLength} ký tự.");
}

public sealed class ResultHandlers(IResultRepository results, IReminderRepository reminders, TimeProvider clock,
    ILogger<ResultHandlers> logger) :
    IRequestHandler<ConfirmResultsCommand, ApiResponse<IReadOnlyList<ResultOutcomeDto>>>,
    IRequestHandler<PublishResultsCommand, ApiResponse<IReadOnlyList<ResultOutcomeDto>>>,
    IRequestHandler<UnconfirmResultCommand, TopicResult<ResultOutcomeDto>>,
    IRequestHandler<RemindDeviationCommand, TopicResult<ResultOutcomeDto>>,
    IRequestHandler<GetMyResultQuery, TopicResult<MyResultDto>>
{
    private DateOnly Today => RoundRules.TodayVietnam(clock);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static ResultOutcomeDto Outcome(ThesisTopic topic, bool ok, string message) =>
        new() { TopicId = topic.Id, Code = topic.Code, Title = topic.Title, Ok = ok, Message = message };

    private static ResultOutcomeDto Skipped(ThesisTopic topic, string reason) => Outcome(topic, false, $"Bỏ qua: {reason}");

    // Từng đề tài một transaction: đề tài không hợp lệ giữ nguyên và có lý do (PDR-049).
    private async Task<ApiResponse<IReadOnlyList<ResultOutcomeDto>>> Batch(IReadOnlyList<Guid> ids,
        Func<ResultContext, Task<ResultOutcomeDto>> process, CancellationToken ct)
    {
        var outcomes = new List<ResultOutcomeDto>();
        foreach (var id in ids.Distinct())
        {
            ResultContext? context = null;
            // Đề tài trước đã commit nên lỗi ngoài dự kiến chỉ làm hỏng kết quả của đúng đề tài đó.
            try
            {
                context = await results.LoadAsync(id, ct);
                outcomes.Add(context is null
                    ? new ResultOutcomeDto { TopicId = id, Message = $"Bỏ qua: {TopicRules.NotFoundMessage}" }
                    : await process(context));
            }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogError(error, "Result processing failed for topic {TopicId}", id);
                outcomes.Add(context is null
                    ? new ResultOutcomeDto { TopicId = id, Message = ResultPolicy.UnexpectedErrorMessage }
                    : Outcome(context.Topic, false, ResultPolicy.UnexpectedErrorMessage));
            }
        }
        return ApiResponse<IReadOnlyList<ResultOutcomeDto>>.Ok(outcomes);
    }

    public Task<ApiResponse<IReadOnlyList<ResultOutcomeDto>>> Handle(ConfirmResultsCommand request, CancellationToken ct) =>
        Batch(request.TopicIds!, async context =>
        {
            var (topic, round, scores) = context;
            if (ResultRules.ConfirmBlocker(topic, round, scores, Today) is { } blocker) return Skipped(topic, blocker);
            var history = TopicMapping.History(topic, request.ActorId, TopicHistoryCategories.Score, "Xác nhận kết quả", Now,
                $"Điểm KL: {Totals(scores, round)}");
            var confirmed = await results.ConfirmAsync(topic.Id,
                current => ResultRules.GradingStatus(current.Students.Select(s => s.Id).ToList(), current.Sheets.ToList(), round.GradingConfig)
                    == TopicStatus.Graded,
                history, ct);
            return confirmed
                ? Outcome(topic, true, $"Đã xác nhận kết quả cho cả nhóm ({scores.Students.Count} sinh viên).")
                : Skipped(topic, ResultRules.ChangedMessage);
        }, ct);

    public Task<ApiResponse<IReadOnlyList<ResultOutcomeDto>>> Handle(PublishResultsCommand request, CancellationToken ct) =>
        Batch(request.TopicIds!, async context =>
        {
            var (topic, round, scores) = context;
            var today = Today;
            if (ResultRules.PublishBlocker(topic, round, scores, today) is { } blocker) return Skipped(topic, blocker);
            var now = Now;
            var batch = Guid.NewGuid();
            var notifications = scores.Students.Select(s => new Notification
            {
                BatchId = batch,
                RecipientUserId = s.Id,
                SenderUserId = request.ActorId,
                Kind = NotificationKinds.Result,
                Text = $"Giáo vụ đã công bố kết quả khóa luận của đề tài {topic.Code}.",
                Href = $"/de-tai/{topic.Id}",
                CreatedAt = now
            }).ToList();
            var published = await results.PublishAsync(topic.Id, ResultRules.FinalDeadlinePassed(topic, round, today), now,
                TopicMapping.History(topic, request.ActorId, TopicHistoryCategories.Status, "Công bố kết quả", now, "Đã hoàn tất"),
                version => TopicMapping.History(topic, null, TopicHistoryCategories.Submission,
                    "Hệ thống chốt bản khóa luận cuối", now, $"Bản {version.VersionNo} · {version.FileName}"),
                notifications, ct);
            return published
                ? Outcome(topic, true, $"Đã công bố cho cả nhóm ({scores.Students.Count} sinh viên). Sinh viên đã nhận thông báo.")
                : Skipped(topic, ResultRules.ChangedMessage);
        }, ct);

    public async Task<TopicResult<ResultOutcomeDto>> Handle(UnconfirmResultCommand request, CancellationToken ct)
    {
        var context = await results.LoadAsync(request.TopicId, ct);
        if (context is null) return Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        var (topic, round, _) = context;
        if (topic.Status == TopicStatus.Completed) return Fail(TopicResultStatus.Conflict, ResultRules.PublishedNoUnconfirmMessage);
        if (topic.Status != TopicStatus.Confirmed) return Fail(TopicResultStatus.Conflict, ResultRules.NotConfirmedUnconfirmMessage);
        if (round.Status != RoundStatus.Running) return Fail(TopicResultStatus.Conflict, ResultRules.RoundNotRunningMessage);
        var history = TopicMapping.History(topic, request.ActorId, TopicHistoryCategories.Score, "Hủy xác nhận kết quả", Now,
            $"Đã xác nhận → Đã cho điểm · Lý do: {request.Reason!.Trim()}");
        if (!await results.UnconfirmAsync(topic.Id, history, ct)) return Fail(TopicResultStatus.Conflict, ResultRules.ChangedMessage);
        const string message = "Đã hủy xác nhận. Đề tài về Đã cho điểm, giảng viên sửa lại được phiếu.";
        return TopicResult<ResultOutcomeDto>.Ok(Outcome(topic, true, message), message);
    }

    public async Task<TopicResult<ResultOutcomeDto>> Handle(RemindDeviationCommand request, CancellationToken ct)
    {
        var context = await results.LoadAsync(request.TopicId, ct);
        if (context is null) return Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        var (topic, round, scores) = context;
        if (ResultRules.RemindBlocker(topic, round, scores, Today) is { } blocker) return Fail(TopicResultStatus.Conflict, blocker);

        var today = Today;
        var key = ResultPolicy.ReminderKey(topic.Id);
        var targets = ResultRules.ReminderRecipients(topic, round, scores);
        var done = (await reminders.ListSentRecipientsAsync(round.Id, key, today, ct)).ToHashSet();
        var recipients = targets.Where(id => !done.Contains(id)).ToList();
        if (targets.Count > 0 && recipients.Count == 0)
            return Fail(TopicResultStatus.Conflict, ResultPolicy.AlreadyRemindedMessage);
        var body = string.IsNullOrWhiteSpace(request.Message) ? ResultPolicy.DefaultReminder : request.Message.Trim();
        var now = Now;
        var batch = Guid.NewGuid();
        var notifications = recipients.Select(id => new Notification
        {
            BatchId = batch,
            RecipientUserId = id,
            SenderUserId = request.ActorId,
            Kind = NotificationKinds.Result,
            Text = $"[Lệch điểm] {topic.Code} · đề nghị xem lại phiếu\n{body}",
            Href = $"/de-tai/{topic.Id}",
            CreatedAt = now
        }).ToList();
        var saved = await results.AddReminderAsync(
            recipients.Select(id => new ReminderDispatch
            {
                RoundId = round.Id, Key = key, DueDate = today, RecipientUserId = id, CreatedAt = now
            }).ToList(),
            TopicMapping.History(topic, request.ActorId, TopicHistoryCategories.Score, "Gửi nhắc lệch điểm", now, body),
            notifications, ct);
        if (!saved) return Fail(TopicResultStatus.Conflict, ResultPolicy.AlreadyRemindedMessage);
        var message = $"Đã gửi nhắc cho {recipients.Count} giảng viên có điểm lệch.";
        if (targets.Count > recipients.Count)
            message += $" {targets.Count - recipients.Count} người đã được nhắc hôm nay nên không gửi lại.";
        return TopicResult<ResultOutcomeDto>.Ok(Outcome(topic, true, message), message);
    }

    public async Task<TopicResult<MyResultDto>> Handle(GetMyResultQuery request, CancellationToken ct)
    {
        var context = await results.LoadAsync(request.TopicId, ct);
        // Không phải thành viên nhóm thì như không có đề tài.
        if (context is null || context.Scores.Students.All(s => s.Id != request.StudentId))
            return TopicResult<MyResultDto>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        var published = context.Topic.Status == TopicStatus.Completed;
        return TopicResult<MyResultDto>.Ok(new MyResultDto
        {
            TopicId = context.Topic.Id,
            Published = published,
            Result = published
                ? ResultMapping.Fill(new StudentScoresDto(), ResultRules.Scores(context.Scores.Sheets, request.StudentId), context.Round.GradingConfig)
                : null
        });
    }

    // Ghi điểm khóa luận lúc xác nhận để giải thích được khi mở lại (PDR-005).
    private static string Totals(TopicScores scores, ThesisRound round) => string.Join("; ", scores.Students.Select(s =>
        $"{s.UserCode}: {(ResultRules.Total(ResultRules.Scores(scores.Sheets, s.Id), round.GradingConfig) is { } t ? ScoreRules.Format(t) : "—")}"));

    private static TopicResult<ResultOutcomeDto> Fail(TopicResultStatus status, string message) =>
        TopicResult<ResultOutcomeDto>.Fail(status, message);
}
