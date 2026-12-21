using Backend.Application.Common.Security;
using Backend.Application.Common.Storage;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Backend.Infrastructure.Data;

// Đợt demo dựng sẵn cho máy dev (cờ SeedDemoRound): ngày mốc cố định từ 20/12/2026, đi cùng giờ giả lập.
// Có sẵn 4 giảng viên và 10 sinh viên (mật khẩu = mã) cùng tài khoản mẫu SV 22520001 và GV0001, 7 đề tài mẫu (4 có lời mời giữ chỗ, 3 rỗng), chưa có nhóm.
// Mỗi lần API khởi động: xóa đợt demo của lần chạy trước cùng mọi thao tác trong đó rồi dựng lại. Tài khoản và đợt khác giữ nguyên.
public static class DemoRoundSeeder
{
    public const string RoundName = "Đợt demo KLTN";
    public static readonly DateOnly StartDate = new(2026, 12, 20);

    // (mốc, bắt đầu, kết thúc, hạn nộp trễ)
    public static readonly IReadOnlyList<(MilestoneKey Key, DateOnly Start, DateOnly End, DateOnly? LateEnd)> Schedule =
    [
        (MilestoneKey.TopicSubmission, new(2026, 12, 20), new(2026, 12, 26), null),
        (MilestoneKey.TopicRegistration, new(2026, 12, 27), new(2027, 1, 2), null),
        (MilestoneKey.Outline, new(2027, 1, 3), new(2027, 1, 16), new(2027, 1, 19)),
        (MilestoneKey.Midterm, new(2027, 1, 17), new(2027, 2, 13), new(2027, 2, 16)),
        (MilestoneKey.Final, new(2027, 2, 14), new(2027, 3, 13), new(2027, 3, 16)),
        (MilestoneKey.ReviewSchedule, new(2027, 3, 14), new(2027, 3, 27), null),
        (MilestoneKey.DefenseSchedule, new(2027, 3, 28), new(2027, 4, 10), null),
        (MilestoneKey.Grading, new(2027, 3, 14), new(2027, 4, 10), null),
        (MilestoneKey.Finalize, new(2027, 4, 11), new(2027, 4, 17), null)
    ];

    private static readonly (string Code, string Name)[] Lecturers =
    [
        ("GV1001", "Nguyễn Minh Quân"), ("GV1002", "Phạm Thu Hà"), ("GV1003", "Võ Đức Thịnh"), ("GV1004", "Đặng Ngọc Lan")
    ];

    private static readonly (string Code, string Name)[] Students =
    [
        ("23520001", "Trần Gia Bảo"), ("23520002", "Lê Hoàng Yến"), ("23520003", "Ngô Tuấn Kiệt"), ("23520004", "Bùi Khánh Linh"),
        ("23520005", "Huỳnh Nhật Minh"), ("23520006", "Phan Thảo Vy"), ("23520007", "Đỗ Quốc Huy"), ("23520008", "Mai Anh Thư"),
        ("23520009", "Lý Thành Đạt"), ("23520010", "Vũ Hải Nam")
    ];

    // Tài khoản mẫu của nhóm (SeedDevelopmentUsers) cũng vào đợt để đăng nhập là thấy ngay đợt demo.
    private static readonly (string Code, UserRole Role)[] SampleAccounts =
        [("22520001", UserRole.Student), ("GV0001", UserRole.Lecturer)];

    // Đề tài mẫu (GV gửi ở mốc 1, chưa công bố): vừa có lời mời giữ chỗ sinh viên, vừa có đề tài rỗng.
    // (giảng viên, tên, lĩnh vực, mô tả, yêu cầu, mã sinh viên được mời)
    private static readonly (string Lecturer, string Title, string Field, string Description, string Requirements, string[] Invited)[] SampleTopics =
    [
        ("GV1001", "Hệ thống gợi ý đề tài khóa luận bằng xử lý ngôn ngữ tự nhiên", "Trí tuệ nhân tạo",
            "Xây dựng hệ thống gợi ý đề tài phù hợp cho sinh viên dựa trên mô tả sở thích và kỹ năng.",
            "Biết Python, có nền tảng học máy cơ bản.", ["23520001"]),
        ("GV1001", "Ứng dụng quản lý thư viện số cho khoa", "Công nghệ phần mềm",
            "Quản lý tài liệu, mượn trả và tìm kiếm toàn văn cho thư viện số của khoa.",
            "Biết ASP.NET Core hoặc Node.js, SQL.", ["23520003", "23520004"]),
        ("GV1002", "Nền tảng đặt lịch khám bệnh trực tuyến", "Công nghệ phần mềm",
            "Đặt, đổi, hủy lịch khám và nhắc lịch qua email cho phòng khám nhỏ.", "Biết lập trình web.", []),
        ("GV1002", "Chatbot hỗ trợ tư vấn tuyển sinh", "Trí tuệ nhân tạo",
            "Chatbot trả lời câu hỏi tuyển sinh từ tài liệu của khoa, có trích nguồn.", "Biết Python hoặc JavaScript.", ["22520001"]),
        ("GV0001", "Hệ thống chấm bài lập trình tự động", "Công nghệ phần mềm",
            "Chạy mã nộp trong môi trường cô lập, so kết quả với bộ kiểm thử và chấm điểm.", "Biết Docker cơ bản.", []),
        ("GV0001", "Phân tích cảm xúc đánh giá sản phẩm tiếng Việt", "Khoa học dữ liệu",
            "Phân loại cảm xúc đánh giá sản phẩm từ sàn thương mại điện tử.", "Biết Python, thư viện xử lý văn bản.", ["23520005"]),
        ("GV1003", "Giám sát chất lượng không khí bằng IoT", "Internet vạn vật",
            "Thu thập dữ liệu cảm biến, hiển thị bản đồ và cảnh báo ngưỡng ô nhiễm.", "Biết lập trình vi điều khiển cơ bản.", [])
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await RemoveRoundAsync(context, scope.ServiceProvider.GetRequiredService<IDocumentStorage>(),
            scope.ServiceProvider.GetRequiredService<ILogger<ApplicationDbContext>>());

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var lecturers = await EnsureUsersAsync(context, hasher, Lecturers, UserRole.Lecturer);
        var students = await EnsureUsersAsync(context, hasher, Students, UserRole.Student);
        var sampleCodes = SampleAccounts.Select(a => a.Code).ToList();
        var samples = (await context.Users.Where(u => sampleCodes.Contains(u.UserCode)).ToListAsync())
            .Where(u => SampleAccounts.Any(a => a.Code == u.UserCode && a.Role == u.Role)).ToList();

        var roundLecturers = lecturers.Concat(samples.Where(u => u.Role == UserRole.Lecturer)).ToList();
        var roundStudents = students.Concat(samples.Where(u => u.Role == UserRole.Student)).ToList();
        var round = BuildRound(roundLecturers, roundStudents);
        context.ThesisRounds.Add(round);
        AddSampleTopics(context, round, roundLecturers.ToDictionary(u => u.UserCode), roundStudents.ToDictionary(u => u.UserCode));
        await context.SaveChangesAsync();
    }

    // Xóa ở lúc khởi động (không phải lúc tắt) để tắt máy hay đóng ngang cửa sổ API thì lần sau vẫn sạch.
    private static async Task RemoveRoundAsync(ApplicationDbContext context, IDocumentStorage storage, ILogger logger)
    {
        var normalized = ThesisRound.NormalizeName(RoundName);
        var roundId = await context.ThesisRounds.Where(r => r.NormalizedName == normalized).Select(r => r.Id).FirstOrDefaultAsync();
        if (roundId == Guid.Empty) return;

        var topicIds = await context.ThesisTopics.Where(t => t.RoundId == roundId).Select(t => t.Id).ToListAsync();
        var files = await context.TopicSubmissions.Where(s => topicIds.Contains(s.TopicId)).Select(s => s.ObjectKey).ToListAsync();
        // Thông báo không có khóa ngoại tới đợt: nhận ra qua đề tài, đường dẫn, lần gửi, hoặc người nhận chỉ ở đợt demo.
        var links = topicIds.Append(roundId).Select(id => id.ToString()).ToList();
        var posts = await context.NotificationPosts.Where(p => p.RoundId == roundId).Select(p => p.Id).ToListAsync();
        var demoOnly = await context.RoundParticipants.Where(p => p.RoundId == roundId &&
                !context.RoundParticipants.Any(o => o.UserId == p.UserId && o.RoundId != roundId))
            .Select(p => p.UserId).ToListAsync();
        var roundKey = roundId.ToString();

        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            await context.Notifications.Where(n => (n.TopicId != null && topicIds.Contains(n.TopicId.Value)) || posts.Contains(n.BatchId) ||
                demoOnly.Contains(n.RecipientUserId) || links.Any(id => n.Href.Contains(id))).ExecuteDeleteAsync();
            // Phiếu điểm chặn xóa đề tài và hội đồng (Restrict) nên xóa trước; phần còn lại xóa theo đợt (Cascade).
            await context.ScoreSheetLogs.Where(l => context.ScoreSheets.Any(s => s.Id == l.SheetId && topicIds.Contains(s.TopicId))).ExecuteDeleteAsync();
            await context.ScoreSheets.Where(s => topicIds.Contains(s.TopicId)).ExecuteDeleteAsync();
            await context.EvaluationTemplateAssignments.Where(a => a.RoundId == roundKey).ExecuteDeleteAsync();
            await context.EvaluationTemplateAssignmentHistory.Where(a => a.RoundId == roundKey).ExecuteDeleteAsync();
            await context.ThesisRounds.Where(r => r.Id == roundId).ExecuteDeleteAsync();
            await transaction.CommitAsync();
        }

        try
        {
            foreach (var key in files) await storage.DeleteAsync(key);
        }
        catch (StorageUnavailableException e)
        {
            logger.LogWarning(e, "Không xóa được tệp bài nộp của đợt demo cũ; dữ liệu trong database đã xóa.");
        }
    }

    private static void AddSampleTopics(ApplicationDbContext context, ThesisRound round,
        IReadOnlyDictionary<string, User> lecturers, IReadOnlyDictionary<string, User> students)
    {
        var sentAt = StartDate.ToDateTime(new TimeOnly(2, 0), DateTimeKind.Utc); // 9:00 giờ VN, ngày đầu mốc 1
        var number = 0;
        foreach (var (lecturerCode, title, field, description, requirements, invited) in SampleTopics)
        {
            if (!lecturers.TryGetValue(lecturerCode, out var lecturer)) continue;
            var invitedStudents = invited.Where(students.ContainsKey).Select(code => students[code]).ToList();
            var at = sentAt.AddMinutes(++number);
            var topic = new ThesisTopic
            {
                RoundId = round.Id, Number = number, Title = title, Field = field, Description = description, Requirements = requirements,
                SupervisorId = lecturer.Id, Source = TopicSource.Lecturer, Status = TopicStatus.NotRegistered, CreatedAt = at
            };
            topic.History.Add(new TopicHistoryEntry
            {
                TopicId = topic.Id, ActorUserId = lecturer.Id, Category = TopicHistoryCategories.Status,
                Action = TopicHistoryActions.LecturerSubmitted, CreatedAt = at
            });
            context.ThesisTopics.Add(topic);
            if (invitedStudents.Count == 0) continue;

            topic.History.Add(new TopicHistoryEntry
            {
                TopicId = topic.Id, ActorUserId = lecturer.Id, Category = TopicHistoryCategories.Group, Action = ReservationRules.Invite,
                Detail = string.Join(", ", invitedStudents.Select(u => u.FullName)), CreatedAt = at
            });
            var batch = Guid.NewGuid();
            foreach (var student in invitedStudents)
            {
                context.TopicReservations.Add(new TopicReservation
                {
                    TopicId = topic.Id, RoundId = round.Id, StudentId = student.Id, CreatedById = lecturer.Id, CreatedAt = at
                });
                context.Notifications.Add(new Notification
                {
                    BatchId = batch, RecipientUserId = student.Id, SenderUserId = lecturer.Id, Kind = NotificationKinds.Reservation, CreatedAt = at,
                    Text = $"{lecturer.FullName} mời bạn giữ chỗ ở đề tài “{title}”. Xác nhận hoặc từ chối trong thời gian đăng ký.",
                    Href = $"/sv/dot/{round.Id}?tab=de-tai"
                });
            }
        }
    }

    public static ThesisRound BuildRound(IEnumerable<User> lecturers, IEnumerable<User> students)
    {
        var openedAt = StartDate.ToDateTime(new TimeOnly(1, 0), DateTimeKind.Utc); // 8:00 giờ VN
        var round = new ThesisRound
        {
            Name = RoundName,
            NormalizedName = ThesisRound.NormalizeName(RoundName),
            Program = "Văn bằng 1",
            PeriodLabel = "HK2 2026–2027",
            Status = RoundStatus.Running,
            LecturerLoadMax = RoundRules.DefaultLecturerLoadMax,
            MaxGroupSize = RoundRules.DefaultMaxGroupSize,
            OpenedAt = openedAt,
            CreatedAt = openedAt
        };
        round.Milestones = Schedule.Select(m => new RoundMilestone
        {
            RoundId = round.Id,
            Key = m.Key,
            StartDate = m.Start,
            EndDate = m.End,
            RemindDaysBefore = ReminderRules.DefaultDays(m.Key),
            AllowLate = ThesisRound.HasLateToggle(m.Key) ? m.LateEnd is not null : null,
            LateEndDate = m.LateEnd
        }).ToList();
        round.Participants =
        [
            .. lecturers.Select(u => new RoundParticipant { RoundId = round.Id, UserId = u.Id, Kind = ParticipantKind.Lecturer }),
            .. students.Select(u => new RoundParticipant { RoundId = round.Id, UserId = u.Id, Kind = ParticipantKind.Student })
        ];
        return round;
    }

    private static async Task<List<User>> EnsureUsersAsync(ApplicationDbContext context, IPasswordHasher hasher,
        (string Code, string Name)[] people, UserRole role)
    {
        var codes = people.Select(p => p.Code).ToList();
        var existing = await context.Users.Where(u => codes.Contains(u.UserCode)).ToListAsync();
        var users = new List<User>();
        foreach (var (code, name) in people)
        {
            var user = existing.FirstOrDefault(u => u.UserCode == code);
            if (user is null)
            {
                user = new User
                {
                    UserCode = code,
                    FullName = name,
                    Email = User.NormalizeEmail(role == UserRole.Student ? $"sv.{code}@qlkltn.local" : $"{code.ToLowerInvariant()}@qlkltn.local"),
                    PasswordHash = hasher.Hash(code),
                    Role = role,
                    MustChangePassword = false,
                    ClassName = role == UserRole.Student ? "KTPM2023" : null,
                    Department = role == UserRole.Lecturer ? "Công nghệ phần mềm" : null
                };
                context.Users.Add(user);
            }
            // Mã đã có nhưng khác vai trò thì bỏ qua, không gán nhầm vào đợt.
            if (user.Role == role) users.Add(user);
        }
        return users;
    }
}
