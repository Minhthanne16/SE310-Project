using System.Globalization;
using System.Text;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Rounds;

// Tab Sinh viên ở trang đợt của Giảng viên (PDR-079, P7): mỗi Sinh viên của đợt kèm trạng thái nhóm.
public static class RoundStudentStates
{
    public const string NoGroup = "NoGroup";
    // Có sau P9a (giữ chỗ); trước đó không dùng.
    public const string Reserved = "Reserved";
    public const string InGroup = "InGroup";
}

public sealed class RoundStudentStatusDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string State { get; set; } = RoundStudentStates.NoGroup;
    // Chỉ có khi Sinh viên ở nhóm do chính Giảng viên hướng dẫn (G2: tạm, không lộ nhóm của Giảng viên khác).
    public string? TopicCode { get; set; }
}

public sealed class RoundStudentBoardDto
{
    public int MaxGroupSize { get; set; }
    public int Total { get; set; }
    public List<RoundStudentStatusDto> Items { get; set; } = [];
}

public sealed record GetRoundStudentBoardQuery(Guid RoundId, Guid LecturerId, string? Search, int? Limit, int? Offset)
    : IRequest<TopicResult<RoundStudentBoardDto>>;

public sealed class GetRoundStudentBoardHandler(IRoundRepository rounds, ITopicRepository topics, IGroupRepository groups, TimeProvider clock)
    : IRequestHandler<GetRoundStudentBoardQuery, TopicResult<RoundStudentBoardDto>>
{
    public const int MaxLimit = 200;

    public async Task<TopicResult<RoundStudentBoardDto>> Handle(GetRoundStudentBoardQuery request, CancellationToken ct)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null || !RoundMapping.CanView(round, request.LecturerId))
            return TopicResult<RoundStudentBoardDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);
        if (!round.Participants.Any(p => p.UserId == request.LecturerId && p.Kind == ParticipantKind.Lecturer
            && (p.IsSupervisor || p.IsReviewer || p.IsCommittee)))
            return TopicResult<RoundStudentBoardDto>.Fail(TopicResultStatus.Forbidden,
                "Chỉ giảng viên có vai trò trong đợt xem được danh sách sinh viên.");

        var students = round.Participants.Where(p => p.Kind == ParticipantKind.Student && p.User is not null)
            .Select(p => p.User!).ToList();
        var grouped = await groups.GetGroupedStudentIdsAsync(round.Id, students.Select(s => s.Id).ToList(), ct);
        var mine = (await topics.ListByRoundAsync(round.Id, request.LecturerId, ct))
            .Where(t => t.GroupId is not null && t.Status is not (TopicStatus.Rejected or TopicStatus.Cancelled))
            .ToList();
        var myGroups = await groups.GetGroupsAsync(mine.Select(t => t.GroupId!.Value).Distinct().ToList(), ct);
        var myTopicOf = new Dictionary<Guid, string>();
        foreach (var topic in mine)
            if (myGroups.TryGetValue(topic.GroupId!.Value, out var group))
                foreach (var m in group.Members) myTopicOf[m.StudentId] = topic.Code;

        // P9: sinh viên đang có lời mời giữ chỗ còn hiệu lực (chưa hết hạn) mà chưa vào nhóm.
        var today = RoundRules.TodayVietnam(clock);
        var reserved = ReservationRules.Expired(round, today)
            ? new HashSet<Guid>()
            : (await topics.ListPendingReservationsAsync([round.Id], ct)).Select(r => r.StudentId).ToHashSet();
        var keyword = Fold(request.Search);
        var rows = students
            .Where(s => keyword.Length == 0 || Fold(s.UserCode).Contains(keyword) || Fold(s.FullName).Contains(keyword))
            .OrderBy(s => s.UserCode, StringComparer.Ordinal)
            .Select(s => new RoundStudentStatusDto
            {
                Id = s.Id, Code = s.UserCode, Name = s.FullName, Unit = s.ClassName ?? string.Empty,
                State = grouped.Contains(s.Id) ? RoundStudentStates.InGroup
                    : reserved.Contains(s.Id) ? RoundStudentStates.Reserved : RoundStudentStates.NoGroup,
                TopicCode = myTopicOf.GetValueOrDefault(s.Id)
            }).ToList();
        var limit = Math.Clamp(request.Limit ?? 50, 1, MaxLimit);
        return TopicResult<RoundStudentBoardDto>.Ok(new RoundStudentBoardDto
        {
            MaxGroupSize = RoundRules.EffectiveMaxGroupSize(round.MaxGroupSize),
            Total = rows.Count,
            Items = rows.Skip(Math.Max(0, request.Offset ?? 0)).Take(limit).ToList()
        });
    }

    // Tìm không phân biệt hoa thường và dấu (đ → d).
    private static string Fold(string? text)
    {
        var plain = (text ?? string.Empty).Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in plain)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }
}
