using Backend.Application.Common;
using Backend.Application.Councils;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Statistics;

public sealed record GetOverviewStatisticsQuery : IRequest<TopicResult<OverviewStatisticsDto>>;

public static class AttentionAlertKinds
{
    public const string LecturerBelowMin = "LecturerBelowMin";
    public const string LecturerAboveMax = "LecturerAboveMax";
    public const string StudentsWithoutGroup = "StudentsWithoutGroup";
    public const string TopicsWithoutReviewer = "TopicsWithoutReviewer";
    public const string TopicsWithoutCouncil = "TopicsWithoutCouncil";
    public const string CouncilConflicts = "CouncilConflicts";
    public const string MilestoneMissing = "MilestoneMissing";
    public const string LateSubmissions = "LateSubmissions";
    public const string ScoreDeviation = "ScoreDeviation";
    // PDR-079: giữ chỗ sắp hết hạn. Chỉ khai báo; tính thật ở P9c khi có bảng giữ chỗ.
    public const string ReservationExpiring = "ReservationExpiring";
}

// Thao tác một nút trên dòng Cần xử lý (PDR-077, PDR-079); dùng lại endpoint nhắc đã có.
public static class AttentionAlertActions
{
    public const string RemindStudents = "RemindStudents"; // POST /api/rounds/{id}/reminders/unassigned-students
    public const string RemindLecturers = "RemindLecturers"; // POST /api/rounds/{id}/reminders/lecturers-below-min
}

public sealed class RoundOverviewDto
{
    public Guid RoundId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? CurrentMilestoneKey { get; set; }
    public int TopicCount { get; set; }
    public int StudentsWithGroup { get; set; }
    public int StudentCount { get; set; }
    public int TopicsWithReviewer { get; set; }
    // Đề tài đủ bốn điểm: trạng thái hiệu lực Đã cho điểm, Có lệch điểm, Đã xác nhận, Đã hoàn tất.
    public int? TopicsScored { get; set; }
    // Đề tài có trạng thái hiệu lực Có lệch điểm.
    public int? TopicsWithDeviation { get; set; }
}

public sealed class AttentionAlertDto
{
    public string Kind { get; set; } = string.Empty;
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Target { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    // Một trong AttentionAlertActions, null khi dòng chỉ là liên kết.
    public string? Action { get; set; }
}

// Khối "Mới cập nhật" (PDR-079, OQ-041(a): tạm bốn loại, giữ 7 ngày, tối đa 10 dòng).
public static class OverviewFeedKinds
{
    public const string LecturerSubmitted = "LecturerSubmitted";
    public const string RegistrationCancelled = "RegistrationCancelled";
    public const string ScoresComplete = "ScoresComplete";
    public const string ProposalRejected = "ProposalRejected";
}

public sealed class OverviewFeedItemDto
{
    public string Kind { get; set; } = string.Empty;
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public Guid? TopicId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime At { get; set; }
    public string Target { get; set; } = string.Empty;
}

public sealed class OverviewStatisticsDto
{
    public List<RoundOverviewDto> Rounds { get; set; } = [];
    public List<AttentionAlertDto> Alerts { get; set; } = [];
    // Mới nhất trước, tối đa FeedLimit dòng, chỉ đợt đang diễn ra.
    public List<OverviewFeedItemDto> Feed { get; set; } = [];
}

public sealed class GetOverviewStatisticsHandler(
    IRoundRepository rounds,
    ITopicRepository topicRepository,
    ISender sender,
    TimeProvider clock)
    : IRequestHandler<GetOverviewStatisticsQuery, TopicResult<OverviewStatisticsDto>>
{
    public const int UpcomingThresholdDays = 7; // OQ-033(d)
    // OQ-041(c): tạm 2 ngày; dùng ở P9c khi tính ReservationExpiring.
    public const int ReservationExpiringDays = 2;
    // OQ-041(a): tạm giữ 7 ngày, tối đa 10 dòng.
    public const int FeedDays = 7;
    public const int FeedLimit = 10;
    private static readonly string[] ScoredLabels = ["Đã cho điểm", "Có lệch điểm", "Đã xác nhận", "Đã hoàn tất"];
    private const string DeviationLabel = "Có lệch điểm";

    public async Task<TopicResult<OverviewStatisticsDto>> Handle(GetOverviewStatisticsQuery request, CancellationToken cancellationToken)
    {
        var today = RoundRules.TodayVietnam(clock);
        var allRounds = await rounds.ListAsync(status: null, program: null, normalizedSearch: null, cancellationToken);

        var roundOverviews = new List<RoundOverviewDto>();
        var alerts = new List<AttentionAlertDto>();
        var runningTopics = new List<(ThesisRound Round, List<TopicDto> Topics)>();

        foreach (var round in allRounds)
        {
            // Mốc hiện tại
            var currentMilestone = round.Milestones
                .FirstOrDefault(m => m.StartDate is { } s && m.EndDate is { } e && today >= s && today <= e);
            var currentMilestoneKey = currentMilestone is not null ? RoundRules.KeyName(currentMilestone.Key) : null;

            // Người tham gia & đề tài
            var studentCount = round.Participants.Count(p => p.Kind == ParticipantKind.Student);
            var studentIds = round.Participants.Where(p => p.Kind == ParticipantKind.Student).Select(p => p.UserId).ToHashSet();

            var roundTopicsResult = await sender.Send(new ListRoundTopicsQuery(round.Id), cancellationToken);
            var topics = roundTopicsResult.Status == TopicResultStatus.Ok && roundTopicsResult.Response.Data is not null
                ? roundTopicsResult.Response.Data.Items
                : [];
            var loads = roundTopicsResult.Status == TopicResultStatus.Ok && roundTopicsResult.Response.Data is not null
                ? roundTopicsResult.Response.Data.Loads
                : [];

            // "Đang giữ đề tài" như ReminderRules và bộ lọc loc=chua-co-de-tai ở tab Sinh viên (QA-03).
            var studentsWithGroup = topics.Where(t => t.Status != "Bị từ chối" && t.Status != "Đã hủy").SelectMany(t => t.Group).Select(g => g.Id).Where(id => studentIds.Contains(id)).Distinct().Count();
            var topicsWithReviewer = topics.Count(t => t.Reviewer != null);

            var statusName = round.Status switch
            {
                RoundStatus.Draft => "Nháp",
                RoundStatus.Running => "Đang diễn ra",
                _ => "Đã kết thúc"
            };

            roundOverviews.Add(new RoundOverviewDto
            {
                RoundId = round.Id,
                Name = round.Name,
                Status = statusName,
                CurrentMilestoneKey = currentMilestoneKey,
                TopicCount = topics.Count,
                StudentsWithGroup = studentsWithGroup,
                StudentCount = studentCount,
                TopicsWithReviewer = topicsWithReviewer,
                // TopicDto.Status là nhãn của trạng thái hiệu lực (TopicRules.Effective), không phải cột thô.
                TopicsScored = topics.Count(t => ScoredLabels.Contains(t.Status)),
                TopicsWithDeviation = topics.Count(t => t.Status == DeviationLabel)
            });

            // Chỉ tính cảnh báo cho đợt đang diễn ra
            if (round.Status == RoundStatus.Running)
            {
                runningTopics.Add((round, topics));
                // a) LecturerBelowMin & LecturerAboveMax (khi đã qua mốc Gửi đề tài)
                var topicSubMilestone = round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.TopicSubmission);
                if (topicSubMilestone?.EndDate is { } endSub && today > endSub)
                {
                    var belowCount = loads.Count(l => l.Level == "below");
                    if (belowCount > 0)
                    {
                        alerts.Add(new AttentionAlertDto
                        {
                            Kind = AttentionAlertKinds.LecturerBelowMin,
                            RoundId = round.Id,
                            RoundName = round.Name,
                            Count = belowCount,
                            Target = $"/giao-vu/dot/{round.Id}?tab=giang-vien",
                            Message = $"{belowCount} giảng viên chưa đủ số đề tài tối thiểu",
                            Action = AttentionAlertActions.RemindLecturers
                        });
                    }

                    var aboveCount = loads.Count(l => l.Level == "over");
                    if (aboveCount > 0)
                    {
                        alerts.Add(new AttentionAlertDto
                        {
                            Kind = AttentionAlertKinds.LecturerAboveMax,
                            RoundId = round.Id,
                            RoundName = round.Name,
                            Count = aboveCount,
                            Target = $"/giao-vu/dot/{round.Id}?tab=giang-vien",
                            Message = $"{aboveCount} giảng viên vượt số đề tài tối đa"
                        });
                    }
                }

                // b) StudentsWithoutGroup (khi đã qua mốc Đăng ký đề tài)
                var regMilestone = round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.TopicRegistration);
                if (regMilestone?.EndDate is { } endReg && today > endReg)
                {
                    var withoutGroup = Math.Max(0, studentCount - studentsWithGroup);
                    if (withoutGroup > 0)
                    {
                        alerts.Add(new AttentionAlertDto
                        {
                            Kind = AttentionAlertKinds.StudentsWithoutGroup,
                            RoundId = round.Id,
                            RoundName = round.Name,
                            Count = withoutGroup,
                            Target = $"/giao-vu/dot/{round.Id}?tab=sinh-vien&loc=chua-co-de-tai",
                            Message = $"{withoutGroup} sinh viên chưa có nhóm",
                            Action = AttentionAlertActions.RemindStudents
                        });
                    }
                }

                // c) TopicsWithoutReviewer (khi mốc Lịch PB sắp tới trong 7 ngày hoặc đang chạy)
                var revMilestone = round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.ReviewSchedule);
                if (revMilestone?.StartDate is { } revStart && (revStart.DayNumber - today.DayNumber) <= UpcomingThresholdDays)
                {
                    var unassigned = topics.Count(t => t.Reviewer == null && t.OutlineApprovedAt != null && t.Group.Count > 0
                        && t.Status != "Đã hoàn tất" && t.Status != "Không đủ điều kiện" && t.Status != "Không có nhóm");
                    if (unassigned > 0)
                    {
                        alerts.Add(new AttentionAlertDto
                        {
                            Kind = AttentionAlertKinds.TopicsWithoutReviewer,
                            RoundId = round.Id,
                            RoundName = round.Name,
                            Count = unassigned,
                            Target = $"/giao-vu/dot/{round.Id}?tab=danh-gia&muc=phan-bien",
                            Message = $"{unassigned} đề tài chưa có phản biện"
                        });
                    }
                }

                // d) TopicsWithoutCouncil & e) CouncilConflicts (dùng GetCouncilBoardQuery)
                var defMilestone = round.Milestones.FirstOrDefault(m => m.Key == MilestoneKey.DefenseSchedule);
                if (defMilestone?.StartDate is { } defStart && (defStart.DayNumber - today.DayNumber) <= UpcomingThresholdDays)
                {
                    var boardResult = await sender.Send(new GetCouncilBoardQuery(round.Id), cancellationToken);
                    if (boardResult.Status == TopicResultStatus.Ok && boardResult.Response.Data is not null)
                    {
                        var board = boardResult.Response.Data;
                        var unscheduled = board.Pool.Count(p => p.Eligible);
                        if (unscheduled > 0)
                        {
                            alerts.Add(new AttentionAlertDto
                            {
                                Kind = AttentionAlertKinds.TopicsWithoutCouncil,
                                RoundId = round.Id,
                                RoundName = round.Name,
                                Count = unscheduled,
                                Target = $"/giao-vu/dot/{round.Id}?tab=danh-gia&muc=hoi-dong",
                                Message = $"{unscheduled} đề tài chưa xếp hội đồng"
                            });
                        }

                        var conflictCouncils = board.Councils.Count(c => c.Conflicts.Count > 0);
                        if (conflictCouncils > 0)
                        {
                            alerts.Add(new AttentionAlertDto
                            {
                                Kind = AttentionAlertKinds.CouncilConflicts,
                                RoundId = round.Id,
                                RoundName = round.Name,
                                Count = conflictCouncils,
                                Target = $"/giao-vu/dot/{round.Id}?tab=danh-gia&muc=hoi-dong",
                                Message = $"{conflictCouncils} hội đồng có xung đột"
                            });
                        }
                    }
                }

                // g) LateSubmissions (OQ-041(c): tạm): đề tài có chặng mà bản mới nhất nộp trễ và GVHD
                // chưa nhận xét/duyệt bản đó; GV xử lý xong thì dòng tự hết.
                // Cùng cờ với bộ lọc loc=nop-tre ở tab Đề tài nên số trên dòng khớp số dòng sau lọc.
                var lateTopics = topics.Count(t => t.LateUnreviewed);
                if (lateTopics > 0)
                {
                    alerts.Add(new AttentionAlertDto
                    {
                        Kind = AttentionAlertKinds.LateSubmissions,
                        RoundId = round.Id,
                        RoundName = round.Name,
                        Count = lateTopics,
                        Target = $"/giao-vu/dot/{round.Id}?tab=de-tai&loc=nop-tre",
                        Message = $"{lateTopics} đề tài nộp trễ chưa được nhận xét"
                    });
                }

                // h) ScoreDeviation: đề tài Có lệch điểm (trạng thái hiệu lực), Giáo vụ chưa xác nhận được (PDR-066).
                var deviations = topics.Count(t => t.Status == DeviationLabel);
                if (deviations > 0)
                {
                    alerts.Add(new AttentionAlertDto
                    {
                        Kind = AttentionAlertKinds.ScoreDeviation,
                        RoundId = round.Id,
                        RoundName = round.Name,
                        Count = deviations,
                        Target = $"/giao-vu/dot/{round.Id}?tab=de-tai&loc=lech-diem",
                        Message = $"{deviations} đề tài có lệch điểm"
                    });
                }

                // i) ReservationExpiring (P9c; OQ-041(c): tạm 2 ngày): lời mời giữ chỗ còn chờ khi mốc đăng ký sắp kết thúc.
                if (TopicRules.MilestoneEnd(round, MilestoneKey.TopicRegistration) is { } regEnd
                    && regEnd >= today && regEnd.DayNumber - today.DayNumber <= ReservationExpiringDays
                    && round.TopicsPublishedAt is not null)
                {
                    // Đếm sinh viên như bộ lọc loc=giu-cho: một sinh viên có thể giữ chỗ ở nhiều đề tài.
                var waiting = (await topicRepository.ListPendingReservationsAsync([round.Id], cancellationToken))
                    .Select(r => r.StudentId).Where(studentIds.Contains).Distinct().Count();
                    if (waiting > 0)
                        alerts.Add(new AttentionAlertDto
                        {
                            Kind = AttentionAlertKinds.ReservationExpiring,
                            RoundId = round.Id,
                            RoundName = round.Name,
                            Count = waiting,
                            Target = $"/giao-vu/dot/{round.Id}?tab=sinh-vien&loc=giu-cho",
                            Message = $"{waiting} sinh viên giữ chỗ chưa xác nhận, hạn {CouncilRules.FormatDay(regEnd)}"
                        });
                }

                // f) MilestoneMissing (mốc kế tiếp chưa có ngày khi mốc trước còn <= 7 ngày hoặc đã kết thúc)
                var ordered = RoundRules.OrderedKeys
                    .Select(k => round.Milestones.FirstOrDefault(m => m.Key == k))
                    .ToList();
                for (var i = 0; i < ordered.Count - 1; i++)
                {
                    var curr = ordered[i];
                    var next = ordered[i + 1];
                    if (curr?.StartDate is { } cStart && curr.EndDate is { } cEnd)
                    {
                        if (today >= cStart && (cEnd.DayNumber - today.DayNumber) <= UpcomingThresholdDays)
                        {
                            if (next is null || next.StartDate is null || next.EndDate is null)
                            {
                                var nextKey = RoundRules.OrderedKeys[i + 1];
                                alerts.Add(new AttentionAlertDto
                                {
                                    Kind = AttentionAlertKinds.MilestoneMissing,
                                    RoundId = round.Id,
                                    RoundName = round.Name,
                                    Count = 1,
                                    Target = $"/giao-vu/dot/{round.Id}?tab=cau-hinh",
                                    Message = $"Mốc “{RoundRules.Name(nextKey)}” chưa được đặt ngày"
                                });
                            }
                        }
                    }
                }
            }
        }

        return TopicResult<OverviewStatisticsDto>.Ok(new OverviewStatisticsDto
        {
            Rounds = roundOverviews,
            Alerts = alerts,
            Feed = await Feed(runningTopics, cancellationToken)
        });
    }

    // "Mới cập nhật": chỉ sự kiện có thể dẫn tới việc của Giáo vụ, tính lúc đọc nên dòng hết điều kiện tự biến mất.
    private async Task<List<OverviewFeedItemDto>> Feed(List<(ThesisRound Round, List<TopicDto> Topics)> running, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-FeedDays);
        var byId = running.SelectMany(r => r.Topics.Select(t => (r.Round, Topic: t))).ToDictionary(x => x.Topic.Id);
        var feed = new List<OverviewFeedItemDto>();
        OverviewFeedItemDto Item(string kind, ThesisRound round, Guid? topicId, string text, DateTime at, string target) => new()
        {
            Kind = kind, RoundId = round.Id, RoundName = round.Name, TopicId = topicId, Text = text,
            At = DateTime.SpecifyKind(at, DateTimeKind.Utc), Target = target
        };
        string TopicTarget(ThesisRound round, Guid topicId) => $"/giao-vu/dot/{round.Id}?tab=de-tai&topic={topicId}";

        var events = await topicRepository.ListHistoryAsync(byId.Keys.ToList(), actions:
            [TopicHistoryActions.LecturerSubmitted, TopicHistoryActions.RegistrationCancelled, TopicHistoryActions.ProposalRejected],
            since: since, cancellationToken: ct);
        var names = await topicRepository.GetUserNamesAsync(
            events.Where(e => e.ActorUserId is not null).Select(e => e.ActorUserId!.Value).Distinct().ToList(), ct);
        string Actor(TopicHistoryEntry e) => e.ActorUserId is { } id && names.TryGetValue(id, out var n) ? n : "Tài khoản đã xóa";

        // Giảng viên gửi đề tài: gom theo (GV, đợt, ngày giờ Việt Nam).
        foreach (var g in events.Where(e => e.Action == TopicHistoryActions.LecturerSubmitted)
                     .GroupBy(e => (Actor: e.ActorUserId, byId[e.TopicId].Round, Day: DateOnly.FromDateTime(e.CreatedAt.AddHours(7)))))
        {
            var last = g.MaxBy(e => e.CreatedAt)!;
            var count = g.Count();
            feed.Add(Item(OverviewFeedKinds.LecturerSubmitted, g.Key.Round, count == 1 ? last.TopicId : null,
                count == 1 ? $"{Actor(last)} đã gửi đề tài {byId[last.TopicId].Topic.Code}" : $"{Actor(last)} đã gửi {count} đề tài",
                last.CreatedAt, count == 1 ? TopicTarget(g.Key.Round, last.TopicId) : $"/giao-vu/dot/{g.Key.Round.Id}?tab=de-tai"));
        }
        foreach (var e in events.Where(e => e.Action == TopicHistoryActions.RegistrationCancelled))
        {
            var (round, topic) = byId[e.TopicId];
            feed.Add(Item(OverviewFeedKinds.RegistrationCancelled, round, topic.Id,
                $"Nhóm {topic.Code} hủy ghi danh", e.CreatedAt, TopicTarget(round, topic.Id)));
        }
        foreach (var e in events.Where(e => e.Action == TopicHistoryActions.ProposalRejected))
        {
            var (round, topic) = byId[e.TopicId];
            // Nhóm có đề xuất bị từ chối về lại danh sách chưa có đề tài: mở tab Sinh viên.
            feed.Add(Item(OverviewFeedKinds.ProposalRejected, round, topic.Id,
                $"Đề xuất {topic.Code} bị {Actor(e)} từ chối", e.CreatedAt, $"/giao-vu/dot/{round.Id}?tab=sinh-vien"));
        }

        // Đủ bốn điểm, chưa lệch: sẵn sàng xác nhận; còn ở đây tới khi Giáo vụ xác nhận (không theo 7 ngày).
        var graded = byId.Values.Where(x => x.Topic.Status == "Đã cho điểm").ToList();
        var lastScore = (await topicRepository.ListHistoryAsync(graded.Select(x => x.Topic.Id).ToList(),
                category: TopicHistoryCategories.Score, cancellationToken: ct))
            .GroupBy(h => h.TopicId).ToDictionary(g => g.Key, g => g.Max(h => h.CreatedAt));
        foreach (var (round, topic) in graded)
            feed.Add(Item(OverviewFeedKinds.ScoresComplete, round, topic.Id,
                $"{topic.Code} đã nhập đủ điểm, sẵn sàng xác nhận",
                lastScore.GetValueOrDefault(topic.Id, topic.UpdatedAt ?? topic.CreatedAt), TopicTarget(round, topic.Id)));

        return feed.OrderByDescending(f => f.At).ThenBy(f => f.Text, StringComparer.Ordinal).Take(FeedLimit).ToList();
    }
}
