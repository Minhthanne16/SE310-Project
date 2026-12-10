using Backend.Application.Evaluations;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;

namespace Backend.Tests;

// Đề tài đang thực hiện của nhóm hai SV: GVHD A, GVPB B, hội đồng đã công bố Chủ tịch C / Thư ký D; E ngoài đề tài.
internal sealed class ScoreWorld
{
    public Guid RoundId, TopicId, CouncilId, Staff, A, B, C, D, E, S1, S2;
    public List<Guid> Students = [];
    public Dictionary<GradingRole, EvaluationTemplate> Templates = [];
    public string RoundKey => RoundId.ToString();
}

// Dựng dữ liệu phiếu điểm thẳng vào database (dùng chung cho test SQLite và PostgreSQL).
internal static class ScoreSeed
{
    private static int _counter;

    public static User NewUser(UserRole role, string name)
    {
        var code = $"U{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        return new User
        {
            UserCode = code, FullName = name, Email = $"{code.ToLowerInvariant()}@example.test",
            PasswordHash = "hash", Role = role, MustChangePassword = false
        };
    }

    // Mẫu 10 điểm: "Nội dung" 4 (2 + 2), "Trình bày" 6 (một hạng mục 6).
    public static EvaluationTemplate NewTemplate(string name)
    {
        var template = new EvaluationTemplate
        {
            Name = name, NormalizedName = EvaluationTemplate.NormalizeName(name), MaxScore = 10m,
            Status = EvaluationTemplateStatus.Active, IsVersionLocked = true
        };
        var content = new EvaluationCriterion { TemplateId = template.Id, Name = "Nội dung", MaxScore = 4m, SortOrder = 0 };
        content.SubCriteria.Add(new EvaluationSubCriterion { CriterionId = content.Id, Name = "Phương pháp", MaxScore = 2m, SortOrder = 0 });
        content.SubCriteria.Add(new EvaluationSubCriterion { CriterionId = content.Id, Name = "Kết quả", MaxScore = 2m, SortOrder = 1 });
        var form = new EvaluationCriterion { TemplateId = template.Id, Name = "Trình bày", MaxScore = 6m, SortOrder = 1 };
        form.SubCriteria.Add(new EvaluationSubCriterion { CriterionId = form.Id, Name = "Báo cáo", MaxScore = 6m, SortOrder = 0 });
        template.Criteria.Add(content);
        template.Criteria.Add(form);
        return template;
    }

    public static TopicSubmission Submission(Guid topicId, Guid studentId, SubmissionKind kind) => new()
    {
        TopicId = topicId, Kind = kind, VersionNo = 1, ObjectKey = $"k/{Guid.NewGuid()}", FileName = "bao-cao.pdf",
        SizeBytes = 100, SubmittedById = studentId
    };

    public static List<ScoreItemInputDto> Items(EvaluationTemplate template, params decimal?[] scores) =>
        template.Criteria.OrderBy(c => c.SortOrder).SelectMany(c => c.SubCriteria.OrderBy(s => s.SortOrder))
            .Zip(scores, (item, score) => new ScoreItemInputDto { ItemId = item.Id, Score = score }).ToList();

    // Ba hạng mục 2 + 2 + 6: điểm phiếu cho trước được tách thành ba điểm hạng mục hợp lệ.
    public static List<ScoreItemInputDto> ItemsFor(EvaluationTemplate template, decimal score)
    {
        var first = Math.Min(2m, score);
        var second = Math.Min(2m, score - first);
        return Items(template, first, second, score - first - second);
    }

    public static async Task<ScoreWorld> SeedAsync(ApplicationDbContext db, bool finalReport = true, bool council = true, bool assignTemplates = true,
        int students = 2)
    {
        var n = Interlocked.Increment(ref _counter);
        var w = new ScoreWorld();
        var staff = NewUser(UserRole.AcademicAffairs, "Giáo vụ");
        var a = NewUser(UserRole.Lecturer, "GV Hướng dẫn");
        var b = NewUser(UserRole.Lecturer, "GV Phản biện");
        var c = NewUser(UserRole.Lecturer, "GV Chủ tịch");
        var d = NewUser(UserRole.Lecturer, "GV Thư ký");
        var e = NewUser(UserRole.Lecturer, "GV Ngoài");
        var s1 = NewUser(UserRole.Student, "SV Một");
        var s2 = NewUser(UserRole.Student, "SV Hai");
        var members = new[] { s1, s2, NewUser(UserRole.Student, "SV Ba") }.Take(students).ToList();
        db.Users.AddRange(staff, a, b, c, d, e);
        db.Users.AddRange(members);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var round = new ThesisRound
        {
            Name = $"Đợt {suffix}", NormalizedName = $"đợt {suffix}", Program = "Văn bằng 1", PeriodLabel = "K1",
            Status = RoundStatus.Running
        };
        db.ThesisRounds.Add(round);
        var group = new ThesisGroup { RoundId = round.Id, RepresentativeId = s1.Id };
        foreach (var member in members)
            group.Members.Add(new GroupMember { GroupId = group.Id, RoundId = round.Id, StudentId = member.Id });
        db.ThesisGroups.Add(group);
        var topic = new ThesisTopic
        {
            RoundId = round.Id, Number = 1, Title = "Đề tài", Description = "Mô tả", Field = "CNPM", SupervisorId = a.Id,
            ReviewerId = b.Id, ReviewerAssignedAt = DateTime.UtcNow, Status = TopicStatus.InProgress, GroupId = group.Id,
            OutlineApprovedAt = DateTime.UtcNow
        };
        db.ThesisTopics.Add(topic);
        if (finalReport) db.TopicSubmissions.Add(Submission(topic.Id, s1.Id, SubmissionKind.Final));
        var defense = new DefenseCouncil
        {
            RoundId = round.Id, Name = $"HĐ {n}", ChairId = c.Id, SecretaryId = d.Id, DefenseDate = new DateOnly(2026, 12, 20),
            Room = $"B{n}", NormalizedRoom = $"b{n}", Status = CouncilStatus.Published
        };
        if (council)
        {
            db.DefenseCouncils.Add(defense);
            db.DefenseSlots.Add(new DefenseSlot
            {
                CouncilId = defense.Id, TopicId = topic.Id, Order = 1, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(8, 45)
            });
        }
        foreach (var role in new[] { GradingRole.Supervisor, GradingRole.Reviewer, GradingRole.Committee })
        {
            var template = NewTemplate($"Mẫu {role} {suffix}");
            db.EvaluationTemplates.Add(template);
            w.Templates[role] = template;
            if (assignTemplates)
                db.EvaluationTemplateAssignments.Add(new EvaluationTemplateAssignment { RoundId = round.Id.ToString(), Role = role, TemplateId = template.Id });
        }
        await db.SaveChangesAsync();
        (w.RoundId, w.TopicId, w.CouncilId) = (round.Id, topic.Id, defense.Id);
        (w.Staff, w.A, w.B, w.C, w.D, w.E, w.S1, w.S2) = (staff.Id, a.Id, b.Id, c.Id, d.Id, e.Id, s1.Id, s2.Id);
        w.Students = members.Select(m => m.Id).ToList();
        return w;
    }
}
