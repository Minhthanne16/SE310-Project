using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Notifications;

// Gửi thông báo thủ công (P08-S01, DESIGN · Gửi thông báo): Giáo vụ gửi sinh viên/giảng viên/cả hai của một đợt,
// giảng viên gửi các nhóm mình hướng dẫn. Bài hiện ở Bảng thông báo, tab Thông báo của đề tài và chuông.
public sealed class SendNoticeDto
{
    // Id do máy khách sinh cho mỗi lần soạn; gửi lặp cùng Id trả lại bài đã gửi (không tạo bản trùng).
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    // Giáo vụ: students | lecturers | all.
    public string? Audience { get; set; }
    // Giảng viên: đề tài có nhóm mình hướng dẫn.
    public List<Guid>? TopicIds { get; set; }
    public string? Title { get; set; }
    public string? Body { get; set; }
}

// Trùng RoundNotification ở frontend (types/round.ts).
public sealed class NoticeDto
{
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Sender { get; set; } = string.Empty;
    // Từ giáo vụ | Từ giảng viên
    public string Source { get; set; } = string.Empty;
    public bool Mine { get; set; }
    public DateTime CreatedAt { get; set; }
    // Chỉ người gửi nhận phạm vi và số người nhận.
    public string? Audience { get; set; }
    public int? RecipientCount { get; set; }
}

public sealed class NoticePageDto
{
    public List<NoticeDto> Items { get; set; } = [];
    public int Total { get; set; }
}

public record SendNoticeCommand(Guid ActorId, bool ActorIsStaff, SendNoticeDto Input) : IRequest<TopicResult<NoticeDto>>;
// Offset cho "Tải thêm": người gửi duyệt hết bài cũ để ẩn (PDR-038).
public record ListNoticesQuery(Guid ViewerId, bool ViewerIsStaff, Guid RoundId, string? Source, string? Search, int? Limit, int? Offset = null)
    : IRequest<TopicResult<NoticePageDto>>;
public record HideNoticeCommand(Guid ActorId, Guid NoticeId) : IRequest<TopicResult<bool>>;
public record ListTopicNoticesQuery(Guid ViewerId, ViewerRole Role, Guid TopicId) : IRequest<TopicResult<List<NoticeDto>>>;

public static class NoticeRules
{
    public const int MaxTitleLength = 200;
    public const int MaxBodyLength = 4000;
    public const int MaxLimit = 200;
    public const string Students = "students";
    public const string Lecturers = "lecturers";
    public const string All = "all";

    public static NoticeDto ToDto(NotificationPost post, Guid viewerId) => new()
    {
        Id = post.Id,
        RoundId = post.RoundId,
        Title = post.Title,
        Body = post.Body,
        Sender = post.Sender?.FullName ?? "Tài khoản đã xóa",
        Source = post.SenderRole == NotificationSenderRoles.AcademicAffairs ? "Từ giáo vụ" : "Từ giảng viên",
        Mine = post.SenderId == viewerId,
        CreatedAt = DateTime.SpecifyKind(post.CreatedAt, DateTimeKind.Utc),
        Audience = post.SenderId == viewerId ? post.Audience : null,
        RecipientCount = post.SenderId == viewerId ? post.RecipientCount : null
    };
}

public sealed class NoticeHandler(INotificationRepository notices, IRoundRepository rounds, ITopicRepository topics,
    IGroupRepository groups, TimeProvider clock) :
    IRequestHandler<SendNoticeCommand, TopicResult<NoticeDto>>,
    IRequestHandler<ListNoticesQuery, TopicResult<NoticePageDto>>,
    IRequestHandler<HideNoticeCommand, TopicResult<bool>>,
    IRequestHandler<ListTopicNoticesQuery, TopicResult<List<NoticeDto>>>
{
    public async Task<TopicResult<NoticeDto>> Handle(SendNoticeCommand request, CancellationToken ct)
    {
        static TopicResult<NoticeDto> Fail(TopicResultStatus status, string message) => TopicResult<NoticeDto>.Fail(status, message);
        var input = request.Input;
        var title = TopicRules.Clean(input.Title);
        var body = TopicRules.Clean(input.Body);
        if (input.Id == Guid.Empty) return Fail(TopicResultStatus.Invalid, "Thiếu mã lần gửi.");
        if (title.Length == 0 || title.Length > NoticeRules.MaxTitleLength)
            return Fail(TopicResultStatus.Invalid, $"Nhập tiêu đề (tối đa {NoticeRules.MaxTitleLength} ký tự).");
        if (body.Length == 0 || body.Length > NoticeRules.MaxBodyLength)
            return Fail(TopicResultStatus.Invalid, $"Nhập nội dung (tối đa {NoticeRules.MaxBodyLength} ký tự).");

        // Gửi lặp cùng Id (bấm hai lần, mạng chậm thử lại) trả bài đã có, không gửi thêm.
        if (await notices.GetPostAsync(input.Id, ct) is { } existing)
            return existing.SenderId == request.ActorId
                ? TopicResult<NoticeDto>.Ok(NoticeRules.ToDto(existing, request.ActorId), "Đã gửi thông báo")
                : Fail(TopicResultStatus.Conflict, "Mã lần gửi đã được dùng.");

        var round = await rounds.GetByIdAsync(input.RoundId, ct);
        if (round is null || round.Status == RoundStatus.Draft) return Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (round.Status == RoundStatus.Finished) return Fail(TopicResultStatus.Conflict, "Đợt đã kết thúc, không gửi thông báo mới.");

        var roundTopics = await topics.ListByRoundAsync(round.Id, cancellationToken: ct);
        var topicGroups = await groups.MembersOf(roundTopics, ct);
        // Sinh viên → đề tài của nhóm mình trong đợt, để bài hiện ở tab Thông báo của đề tài.
        var topicOfStudent = roundTopics.Where(t => t.GroupId is { } g && topicGroups.ContainsKey(g) && TopicRules.CountsTowardLoad(t)
                && t.Status is not (TopicStatus.Rejected or TopicStatus.Cancelled))
            .SelectMany(t => topicGroups[t.GroupId!.Value].Members.Select(m => (m.StudentId, Topic: t)))
            .GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g => g.First().Topic);

        List<(Guid User, ParticipantKind Kind, Guid? Topic)> recipients;
        string audience;
        if (request.ActorIsStaff)
        {
            var kinds = input.Audience switch
            {
                NoticeRules.Students => new[] { ParticipantKind.Student },
                NoticeRules.Lecturers => new[] { ParticipantKind.Lecturer },
                NoticeRules.All => new[] { ParticipantKind.Student, ParticipantKind.Lecturer },
                _ => null
            };
            if (kinds is null) return Fail(TopicResultStatus.Invalid, "Chọn người nhận: sinh viên, giảng viên hoặc tất cả.");
            recipients = round.Participants.Where(p => kinds.Contains(p.Kind) && p.User?.IsActive != false)
                .Select(p => (p.UserId, p.Kind, p.Kind == ParticipantKind.Student ? topicOfStudent.GetValueOrDefault(p.UserId)?.Id : null))
                .ToList();
            audience = input.Audience switch
            {
                NoticeRules.Students => "Tất cả sinh viên của đợt",
                NoticeRules.Lecturers => "Tất cả giảng viên của đợt",
                _ => "Tất cả người dùng của đợt"
            };
        }
        else
        {
            var ids = (input.TopicIds ?? []).Distinct().ToList();
            if (ids.Count == 0) return Fail(TopicResultStatus.Invalid, "Chọn ít nhất một nhóm.");
            var mine = roundTopics.Where(t => t.SupervisorId == request.ActorId && t.GroupId is { } g && topicGroups.ContainsKey(g)
                && topicOfStudent.Values.Any(x => x.Id == t.Id)).ToList();
            // Giảng viên chỉ gửi cho nhóm mình hướng dẫn trong đợt.
            if (ids.Any(id => mine.All(t => t.Id != id)))
                return Fail(TopicResultStatus.Forbidden, "Chỉ gửi được cho nhóm bạn hướng dẫn trong đợt này.");
            var chosen = mine.Where(t => ids.Contains(t.Id)).OrderBy(t => t.Number).ToList();
            recipients = chosen.SelectMany(t => topicGroups[t.GroupId!.Value].Members
                .Select(m => (m.StudentId, ParticipantKind.Student, (Guid?)t.Id))).ToList();
            audience = chosen.Count == mine.Count && mine.Count > 1
                ? "Tất cả nhóm hướng dẫn"
                : $"Nhóm {string.Join(", ", chosen.Select(t => t.Code))}";
        }
        recipients = recipients.Where(r => r.User != request.ActorId).DistinctBy(r => r.User).ToList();
        if (recipients.Count == 0) return Fail(TopicResultStatus.Conflict, "Không có người nhận trong phạm vi đã chọn.");

        var now = clock.GetUtcNow().UtcDateTime;
        var post = new NotificationPost
        {
            Id = input.Id, RoundId = round.Id, SenderId = request.ActorId,
            SenderRole = request.ActorIsStaff ? NotificationSenderRoles.AcademicAffairs : NotificationSenderRoles.Lecturer,
            Title = title, Body = body, Audience = audience, RecipientCount = recipients.Count, CreatedAt = now
        };
        var rows = recipients.Select(r => new Notification
        {
            BatchId = post.Id, RecipientUserId = r.User, SenderUserId = request.ActorId, Kind = NotificationKinds.Post,
            Text = title, TopicId = r.Topic, CreatedAt = now,
            Href = r.Topic is { } topicId ? $"/de-tai/{topicId}?tab=thong-bao" : r.Kind == ParticipantKind.Lecturer ? RoundMapping.LecturerRoundHref(round.Id) : RoundMapping.StudentRoundHref(round.Id, "tong-quan")
        }).ToList();
        await notices.AddPostAsync(post, rows, ct);
        var saved = (await notices.GetPostAsync(post.Id, ct))!;
        return saved.SenderId == request.ActorId
            ? TopicResult<NoticeDto>.Ok(NoticeRules.ToDto(saved, request.ActorId), $"Đã gửi thông báo tới {saved.RecipientCount} người")
            : Fail(TopicResultStatus.Conflict, "Mã lần gửi đã được dùng.");
    }

    public async Task<TopicResult<NoticePageDto>> Handle(ListNoticesQuery request, CancellationToken ct)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null || (!request.ViewerIsStaff && !RoundMapping.CanView(round, request.ViewerId)))
            return TopicResult<NoticePageDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        var keyword = TopicRules.Clean(request.Search).ToLowerInvariant();
        // Giáo vụ (không lọc "mine") xem mọi bài của đợt, kể cả bài giảng viên gửi nhóm (PDR-079, tab Thông báo).
        var everyPost = request.ViewerIsStaff && request.Source != "mine";
        var items = (await notices.ListPostsAsync(round.Id, request.ViewerId, everyPost, ct))
            .Where(p => request.Source switch
            {
                "giaovu" => p.SenderRole == NotificationSenderRoles.AcademicAffairs,
                // PDR-038: bài đã ẩn không còn trong "Tôi đã gửi" của người gửi.
                "mine" => p.SenderId == request.ViewerId && p.HiddenAt is null,
                _ => true
            })
            .Where(p => keyword.Length == 0 || p.Title.ToLowerInvariant().Contains(keyword)
                || (p.Sender?.FullName ?? string.Empty).ToLowerInvariant().Contains(keyword))
            .Select(p => NoticeRules.ToDto(p, request.ViewerId)).ToList();
        var limit = Math.Clamp(request.Limit ?? 20, 1, NoticeRules.MaxLimit);
        return TopicResult<NoticePageDto>.Ok(new NoticePageDto { Items = items.Skip(Math.Max(0, request.Offset ?? 0)).Take(limit).ToList(), Total = items.Count });
    }

    public async Task<TopicResult<bool>> Handle(HideNoticeCommand request, CancellationToken ct)
    {
        // Người khác (kể cả người nhận) không ẩn hộ được; trả như không tồn tại để không lộ bài của người khác.
        if (await notices.GetPostAsync(request.NoticeId, ct) is not { } post || post.SenderId != request.ActorId)
            return TopicResult<bool>.Fail(TopicResultStatus.NotFound, "Không tìm thấy thông báo bạn đã gửi.");
        await notices.HidePostAsync(post.Id, request.ActorId, clock.GetUtcNow().UtcDateTime, ct);
        return TopicResult<bool>.Ok(true, "Đã ẩn khỏi danh sách đã gửi của bạn");
    }

    public async Task<TopicResult<List<NoticeDto>>> Handle(ListTopicNoticesQuery request, CancellationToken ct)
    {
        var topic = await topics.GetByIdAsync(request.TopicId, ct);
        if (topic is null) return TopicResult<List<NoticeDto>>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        var members = await groups.MembersOf([topic], ct);
        var allowed = request.Role switch
        {
            ViewerRole.AcademicAffairs => true,
            ViewerRole.Lecturer => topic.SupervisorId == request.ViewerId,
            _ => members.Values.Any(g => g.Members.Any(m => m.StudentId == request.ViewerId))
        };
        if (!allowed) return TopicResult<List<NoticeDto>>.Fail(TopicResultStatus.NotFound, TopicRules.NotFoundMessage);
        return TopicResult<List<NoticeDto>>.Ok((await notices.ListPostsForTopicAsync(topic.Id, ct))
            .Select(p => NoticeRules.ToDto(p, request.ViewerId)).ToList());
    }
}
