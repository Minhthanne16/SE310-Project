using Backend.Application.Common;
using Backend.Application.Rounds;
using Backend.Application.Scores;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;
using System.Text;

namespace Backend.Application.Statistics;

public sealed record GetRoundStatisticsQuery(Guid RoundId) : IRequest<TopicResult<RoundStatisticsDto>>;

public sealed class TopicStatisticsRowDto
{
    public TopicDto Topic { get; set; } = new();
    // Mỗi ô phản ánh bằng chứng đã lưu, không suy diễn chặng từ lịch mốc.
    public bool[] Stages { get; set; } = new bool[6];
    public string Progress { get; set; } = string.Empty;
}

public sealed class StatisticsLoadDto : LecturerLoadDto
{
    public string LecturerCode { get; set; } = string.Empty;
    public string LecturerName { get; set; } = string.Empty;
}

public sealed class RoundStatisticsDto
{
    public Guid RoundId { get; set; }
    public string RoundName { get; set; } = string.Empty;
    public string RoundStatus { get; set; } = string.Empty;
    public DateTime SnapshotAt { get; set; }
    public List<TopicStatisticsRowDto> Items { get; set; } = [];
    public List<StatisticsLoadDto> Loads { get; set; } = [];
    public List<ParticipantDto> Students { get; set; } = [];
    // Bảng điểm (PDR-078): mỗi SV của đề tài Đã xác nhận/Đã hoàn tất một dòng; nguồn chung cho CSV, Excel và phân bố.
    public List<GradeRowDto> Grades { get; set; } = [];
    public GradeDistributionDto GradeDistribution { get; set; } = new();
}

// Một dòng bảng điểm. Điểm thành phần là điểm phiếu đã quy thang 10, làm tròn hai chữ số như màn kết quả.
public sealed class GradeRowDto
{
    public Guid StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public Guid TopicId { get; set; }
    public string TopicCode { get; set; } = string.Empty;
    public string TopicTitle { get; set; } = string.Empty;
    public string Supervisor { get; set; } = string.Empty;
    public string Reviewer { get; set; } = string.Empty;
    public string Council { get; set; } = string.Empty;
    public decimal? Chair { get; set; }
    public decimal? Secretary { get; set; }
    public decimal? SupervisorScore { get; set; }
    public decimal? ReviewerScore { get; set; }
    public decimal? Total { get; set; }
    public string Grade { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
}

// Một mức xếp loại của đợt: From ≤ điểm < To (To null ở mức cao nhất, From null ở Không đạt).
public sealed class GradeBucketDto
{
    public string Grade { get; set; } = string.Empty;
    public decimal? From { get; set; }
    public decimal? To { get; set; }
    public int Count { get; set; }
}

public sealed class GradeDistributionDto
{
    public int Topics { get; set; }
    public int Students { get; set; }
    public decimal? Average { get; set; }
    public decimal? Highest { get; set; }
    public decimal? Lowest { get; set; }
    public List<GradeBucketDto> Buckets { get; set; } = [];
}

public sealed class GetRoundStatisticsHandler(
    ISender sender, IRoundRepository rounds, ITopicRepository topics, ISubmissionRepository submissions, TimeProvider clock)
    : IRequestHandler<GetRoundStatisticsQuery, TopicResult<RoundStatisticsDto>>
{
    public async Task<TopicResult<RoundStatisticsDto>> Handle(GetRoundStatisticsQuery request, CancellationToken cancellationToken)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, cancellationToken);
        if (round is null)
            return TopicResult<RoundStatisticsDto>.Fail(TopicResultStatus.NotFound, RoundRules.NotFoundMessage);

        var result = await sender.Send(new ListRoundTopicsQuery(request.RoundId), cancellationToken);
        if (result.Status != TopicResultStatus.Ok || result.Response.Data is null)
            return TopicResult<RoundStatisticsDto>.Fail(result.Status, result.Response.Message);

        var list = result.Response.Data;
        var rows = new List<TopicStatisticsRowDto>(list.Items.Count);
        foreach (var topic in list.Items)
        {
            var reports = topic.Group.Count == 0
                ? []
                : await submissions.ListReportsAsync(topic.Id, cancellationToken);
            var hasGroup = topic.Group.Count > 0 && topic.Status is not
                ("Chờ GV duyệt" or "Bị từ chối" or "Đã hủy");
            var midterm = hasGroup && reports.Any(s => s.Kind == SubmissionKind.Midterm);
            var final = hasGroup && reports.Any(s => s.Kind == SubmissionKind.Final);
            var graded = topic.Status is "Đã cho điểm" or "Có lệch điểm" or "Đã xác nhận" or "Đã hoàn tất";
            var completed = topic.Status == "Đã hoàn tất";
            var stages = new[] { hasGroup, hasGroup && topic.OutlineApprovedAt is not null,
                midterm, final, graded, completed };
            var progress = topic.FinalLockedVersionNo is { } version ? $"Đã chốt Bản {version}"
                : topic.ThesisVersionCount > 0 ? $"{topic.ThesisVersionCount} bản khóa luận · chưa chốt"
                : final ? "Đã nộp báo cáo cuối kỳ"
                : midterm ? "Đã nộp báo cáo giữa kỳ"
                : stages[1] ? "Đã duyệt đề cương"
                : hasGroup ? "Chờ duyệt đề cương" : "—";
            rows.Add(new TopicStatisticsRowDto { Topic = topic, Stages = stages, Progress = progress });
        }

        var students = round.Participants.Where(p => p.Kind == ParticipantKind.Student && p.User is not null)
            .Select(p => RoundMapping.ToParticipant(p.User!)).OrderBy(p => p.Code).ToList();
        var lecturers = round.Participants.Where(p => p.Kind == ParticipantKind.Lecturer && p.User is not null)
            .ToDictionary(p => p.UserId, p => p.User!);
        var loads = list.Loads.Select(load => new StatisticsLoadDto
        {
            LecturerId = load.LecturerId, Count = load.Count, Min = load.Min, Max = load.Max,
            Level = load.Level,
            LecturerCode = lecturers.GetValueOrDefault(load.LecturerId)?.UserCode ?? string.Empty,
            LecturerName = lecturers.GetValueOrDefault(load.LecturerId)?.FullName ?? string.Empty
        }).OrderBy(l => l.LecturerName).ToList();

        var resultDates = (await topics.ListByRoundAsync(round.Id, cancellationToken: cancellationToken))
            .ToDictionary(t => t.Id, t => (Confirmed: Utc(t.ResultConfirmedAt), Published: Utc(t.ResultPublishedAt)));
        var grades = StatisticsGrades.Rows(rows, resultDates);

        return TopicResult<RoundStatisticsDto>.Ok(new RoundStatisticsDto
        {
            RoundId = request.RoundId, RoundName = round.Name, RoundStatus = list.Round.RoundStatus,
            SnapshotAt = clock.GetUtcNow().UtcDateTime, Items = rows, Loads = loads, Students = students,
            Grades = grades, GradeDistribution = StatisticsGrades.Distribution(grades, round.GradingConfig)
        });
    }

    private static DateTime? Utc(DateTime? value) => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}

// Bảng điểm và phân bố điểm theo PDR-078. Hàm thuần.
public static class StatisticsGrades
{
    // Chỉ đề tài đã được Giáo vụ xác nhận (phiếu đã khóa) hoặc đã công bố.
    public static readonly string[] Statuses = [TopicRules.Label(TopicStatus.Confirmed), TopicRules.Label(TopicStatus.Completed)];

    public static List<GradeRowDto> Rows(IEnumerable<TopicStatisticsRowDto> items,
        IReadOnlyDictionary<Guid, (DateTime? Confirmed, DateTime? Published)> dates) =>
        items.Where(i => Statuses.Contains(i.Topic.Status)).OrderBy(i => i.Topic.Code, StringComparer.Ordinal)
            .SelectMany(i => i.Topic.Group.Select(member =>
            {
                var t = i.Topic;
                var score = t.Scores?.FirstOrDefault(s => s.StudentId == member.Id);
                decimal? Of(ScoreRole role) => score?.Scores.GetValueOrDefault(Evaluations.ScoreRules.Label(role));
                var (confirmed, published) = dates.GetValueOrDefault(t.Id);
                return new GradeRowDto
                {
                    StudentId = member.Id, StudentCode = member.Code, StudentName = member.Name, ClassName = member.ClassName,
                    TopicId = t.Id, TopicCode = t.Code, TopicTitle = t.Title, Supervisor = t.Supervisor.Name,
                    Reviewer = t.Reviewer?.Name ?? string.Empty, Council = t.Council ?? string.Empty,
                    Chair = Of(ScoreRole.Chair), Secretary = Of(ScoreRole.Secretary),
                    SupervisorScore = Of(ScoreRole.Supervisor), ReviewerScore = Of(ScoreRole.Reviewer),
                    Total = score?.Total, Grade = score?.Grade ?? string.Empty, Status = t.Status,
                    ConfirmedAt = confirmed, PublishedAt = published
                };
            })).ToList();

    // Phân bố theo các mức xếp loại cấu hình của đợt (PDR-065), cùng tập dòng với bảng điểm.
    public static GradeDistributionDto Distribution(IReadOnlyCollection<GradeRowDto> rows, RoundGradingConfig cfg)
    {
        var totals = rows.Where(r => r.Total is not null).Select(r => r.Total!.Value).ToList();
        GradeBucketDto Bucket(string grade, decimal? from, decimal? to) =>
            new() { Grade = grade, From = from, To = to, Count = rows.Count(r => r.Total is not null && r.Grade == grade) };
        return new GradeDistributionDto
        {
            Topics = rows.Select(r => r.TopicId).Distinct().Count(),
            Students = totals.Count,
            Average = totals.Count == 0 ? null : Math.Round(totals.Average(), 2, MidpointRounding.AwayFromZero),
            Highest = totals.Count == 0 ? null : totals.Max(),
            Lowest = totals.Count == 0 ? null : totals.Min(),
            Buckets =
            [
                Bucket(ThesisGrade.Excellent, cfg.ExcellentMin, null),
                Bucket(ThesisGrade.Good, cfg.GoodMin, cfg.ExcellentMin),
                Bucket(ThesisGrade.Fair, cfg.FairMin, cfg.GoodMin),
                Bucket(ThesisGrade.Average, cfg.AverageMin, cfg.FairMin),
                Bucket(ThesisGrade.Failed, null, cfg.AverageMin)
            ]
        };
    }
}

public static class StatisticsExport
{
    public static readonly string[] TopicHeader =
        ["Mã", "Tên đề tài", "Lĩnh vực", "GV hướng dẫn", "Nhóm", "Nguồn", "Trạng thái", "Tiến độ khóa luận"];
    public static readonly string[] RegistrationHeader =
        ["MSSV", "Họ tên", "Lớp", "Mã đề tài", "Tên đề tài", "GV hướng dẫn", "Trạng thái đăng ký"];
    public static readonly string[] GradeHeader =
        ["MSSV", "Họ tên", "Lớp", "Mã đề tài", "Tên đề tài", "GV hướng dẫn", "GV phản biện", "Hội đồng",
         "CTHĐ", "TKHĐ", "CBHD", "CBPB", "Điểm KL", "Xếp loại", "Trạng thái", "Ngày xác nhận", "Ngày công bố"];

    public static string[] GradeRow(GradeRowDto r) =>
        [r.StudentCode, r.StudentName, r.ClassName, r.TopicCode, r.TopicTitle, r.Supervisor, r.Reviewer, r.Council,
         Score(r.Chair), Score(r.Secretary), Score(r.SupervisorScore), Score(r.ReviewerScore), Score(r.Total), r.Grade, r.Status,
         Date(r.ConfirmedAt), Date(r.PublishedAt)];

    private static string Score(decimal? value) => value is { } v ? ResultRules.Format(v) : string.Empty;

    // Ngày giờ Việt Nam (UTC+7), cùng cách tính với RoundRules.TodayVietnam.
    private static string Date(DateTime? utc) =>
        utc is { } v ? v.AddHours(7).ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

    public static List<TopicStatisticsRowDto> Filter(RoundStatisticsDto statistics, string? status, string? search, Guid? supervisorId) =>
        statistics.Items.Where(row =>
            (string.IsNullOrWhiteSpace(status) || row.Topic.Status == status) &&
            (supervisorId is null || row.Topic.Supervisor.Id == supervisorId) &&
            (string.IsNullOrWhiteSpace(search) ||
             new[] { row.Topic.Code, row.Topic.Title, row.Topic.Supervisor.Code, row.Topic.Supervisor.Name }
                .Concat(row.Topic.Group.SelectMany(m => new[] { m.Code, m.Name }))
                .Any(text => text.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase))))
            .OrderBy(row => row.Topic.Code).ToList();

    public static string[] TopicRow(TopicStatisticsRowDto row)
    {
        var t = row.Topic;
        return [t.Code, t.Title, t.Field, t.Supervisor.Name,
            string.Join("; ", t.Group.Select(m => $"{m.Code} {m.Name}")), t.Source, t.Status, row.Progress];
    }

    public static IEnumerable<string[]> RegistrationRows(RoundStatisticsDto statistics)
    {
        foreach (var student in statistics.Students.OrderBy(s => s.Code))
        {
            var matching = statistics.Items.Where(r => r.Topic.Group.Any(m => m.Id == student.Id))
                .OrderByDescending(r => RegistrationRank(r.Topic.Status)).ThenBy(r => r.Topic.Code).FirstOrDefault();
            var topic = matching?.Topic;
            yield return [student.Code, student.Name, student.Unit,
                topic?.Code ?? "", topic?.Title ?? "", topic?.Supervisor.Name ?? "",
                topic is null ? "Chưa có đề tài" : RegistrationStatus(topic.Status)];
        }
    }

    private static string RegistrationStatus(string status) => status switch
    {
        "Chờ GV duyệt" => "Chờ GV duyệt",
        "Bị từ chối" => "Bị từ chối",
        _ => "Đã đăng ký"
    };

    private static int RegistrationRank(string status) => status switch
    {
        "Chờ GV duyệt" => 2,
        "Bị từ chối" => 1,
        _ => 3
    };

    public static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        // Excel có thể bỏ qua khoảng trắng/control đầu chuỗi khi tìm công thức.
        if (text.AsSpan().TrimStart().StartsWith('=') || text.AsSpan().TrimStart().StartsWith('+') ||
            text.AsSpan().TrimStart().StartsWith('-') || text.AsSpan().TrimStart().StartsWith('@') ||
            text.StartsWith('\t') || text.StartsWith('\r') || text.StartsWith('\n'))
            text = "'" + text;
        return text.IndexOfAny([',', '"', '\r', '\n']) < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
    }

    public static byte[] Csv(string[] header, IEnumerable<string[]> rows)
    {
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(',', header.Select(Escape)));
        foreach (var row in rows) csv.AppendLine(string.Join(',', row.Select(Escape)));
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }
}
