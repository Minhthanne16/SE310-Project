using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;

namespace Backend.Application.Evaluations;

// Kết quả của đề tài cho Giáo vụ, kèm trong TopicDto.result (P07-S03). Vai trò dùng tên enum ScoreRole.
public sealed class TopicResultDto
{
    public decimal WeightChair { get; set; }
    public decimal WeightSecretary { get; set; }
    public decimal WeightSupervisor { get; set; }
    public decimal WeightReviewer { get; set; }
    public decimal DeviationThreshold { get; set; }
    // Chủ tịch, Thư ký của hội đồng đã công bố; GVHD và GVPB đã có ở TopicDto.
    public TopicPersonDto? Chair { get; set; }
    public TopicPersonDto? Secretary { get; set; }
    public List<StudentResultDto> Students { get; set; } = [];
    // Tên người sẽ nhận nhắc lệch điểm; rỗng khi không lệch.
    public List<string> ReminderRecipients { get; set; } = [];
    // null = làm được.
    public string? ConfirmBlocker { get; set; }
    public string? PublishBlocker { get; set; }
    public string? RemindBlocker { get; set; }
}

public class StudentScoresDto
{
    // Điểm thang 10; null = chưa có phiếu.
    public decimal? Chair { get; set; }
    public decimal? Secretary { get; set; }
    public decimal? Supervisor { get; set; }
    public decimal? Reviewer { get; set; }
    // Điểm khóa luận và xếp loại theo cấu hình đợt; null khi chưa đủ bốn điểm.
    public decimal? Total { get; set; }
    public string? Grade { get; set; }
}

public sealed class StudentResultDto : StudentScoresDto
{
    public Guid StudentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<ScoreDeviationDto> Deviations { get; set; } = [];
}

public sealed class ScoreDeviationDto
{
    public string Role { get; set; } = string.Empty;
    // |điểm thành phần − Điểm KL chưa làm tròn|, làm tròn hai chữ số để hiển thị.
    public decimal Difference { get; set; }
}

public sealed class ResultOutcomeDto
{
    public Guid TopicId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool Ok { get; set; }
    public string Message { get; set; } = string.Empty;
}

// GET /api/topics/{id}/results/mine: sinh viên chỉ thấy điểm của chính mình, sau khi công bố.
public sealed class MyResultDto
{
    public Guid TopicId { get; set; }
    public bool Published { get; set; }
    public StudentScoresDto? Result { get; set; }
}

public sealed class ResultIdsDto
{
    public List<Guid>? TopicIds { get; set; }
}

public sealed class UnconfirmResultDto
{
    public string? Reason { get; set; }
}

public sealed class DeviationReminderDto
{
    // Rỗng thì dùng nội dung soạn sẵn.
    public string? Message { get; set; }
}

public static class ResultMapping
{
    private static decimal? Round2(decimal? value) => value is { } v ? decimal.Round(v, 2, MidpointRounding.AwayFromZero) : null;

    public static T Fill<T>(T dto, ScoreSet set, RoundGradingConfig config) where T : StudentScoresDto
    {
        dto.Chair = Round2(set.Chair);
        dto.Secretary = Round2(set.Secretary);
        dto.Supervisor = Round2(set.Supervisor);
        dto.Reviewer = Round2(set.Reviewer);
        dto.Total = ResultRules.Total(set, config);
        dto.Grade = dto.Total is { } total ? ThesisGrade.Classify(total, config) : null;
        return dto;
    }

    public static TopicResultDto ToDto(ThesisTopic topic, ThesisRound round, TopicScores scores, DateOnly today)
    {
        var config = round.GradingConfig;
        var names = new Dictionary<Guid, string>();
        void Name(User? user) { if (user is not null) names[user.Id] = user.FullName; }
        Name(topic.Supervisor);
        Name(topic.Reviewer);
        Name(scores.Chair);
        Name(scores.Secretary);

        TopicPersonDto? Person(User? user) =>
            user is null ? null : new TopicPersonDto { Id = user.Id, Code = user.UserCode, Name = user.FullName };

        var remindBlocker = ResultRules.RemindBlocker(topic, round, scores, today);
        return new TopicResultDto
        {
            WeightChair = config.WeightChair,
            WeightSecretary = config.WeightSecretary,
            WeightSupervisor = config.WeightSupervisor,
            WeightReviewer = config.WeightReviewer,
            DeviationThreshold = config.DeviationThreshold,
            Chair = Person(scores.Chair),
            Secretary = Person(scores.Secretary),
            Students = scores.Students.Select(student =>
            {
                var set = ResultRules.Scores(scores.Sheets, student.Id);
                var dto = Fill(new StudentResultDto { StudentId = student.Id, Code = student.UserCode, Name = student.FullName }, set, config);
                var deviated = ScoreRules.Deviations(set, config);
                if (deviated.Count > 0)
                {
                    var average = ThesisScore.WeightedAverage(set.Chair!.Value, set.Secretary!.Value, set.Supervisor!.Value, set.Reviewer!.Value, config);
                    dto.Deviations = deviated.Select(role => new ScoreDeviationDto
                    {
                        Role = role.ToString(),
                        Difference = decimal.Round(Math.Abs(set.Get(role)!.Value - average), 2, MidpointRounding.AwayFromZero)
                    }).ToList();
                }
                return dto;
            }).ToList(),
            ReminderRecipients = remindBlocker is null
                ? ResultRules.ReminderRecipients(topic, round, scores).Select(id => names.GetValueOrDefault(id, "Giảng viên")).ToList()
                : [],
            ConfirmBlocker = ResultRules.ConfirmBlocker(topic, round, scores, today),
            PublishBlocker = ResultRules.PublishBlocker(topic, round, scores, today),
            RemindBlocker = remindBlocker
        };
    }
}
