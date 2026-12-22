using Backend.Application;
using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Notifications;
using Backend.Infrastructure.Repositories.Rounds;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests.Features.Rounds;

// PDR-077: nhắc trước hạn theo mốc, nhắc thủ công và mặc định số sinh viên mỗi nhóm,
// chạy handler thật trên repository EF Core thật (SQLite trong bộ nhớ).
public sealed class ReminderWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    // 10:00 ngày 01/10/2026 giờ Việt Nam.
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 10, 1, 3, 0, 0, TimeSpan.Zero));

    private readonly User _staff = NewUser("GVU1", UserRole.AcademicAffairs);
    private readonly User _supervisor = NewUser("GV1", UserRole.Lecturer);
    private readonly User _reviewer = NewUser("GV2", UserRole.Lecturer);
    private readonly User _committee = NewUser("GV3", UserRole.Lecturer);
    private readonly User _withTopic = NewUser("SV1", UserRole.Student);
    private readonly User _rejected = NewUser("SV2", UserRole.Student);
    private readonly User _pending = NewUser("SV3", UserRole.Student);
    private readonly User _none = NewUser("SV4", UserRole.Student);
    private Guid _roundId;
    private readonly FailingSave _fault = new();

    public ReminderWorkflowTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection).AddInterceptors(_fault));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
        Seed(db);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    private static User NewUser(string code, UserRole role) => new()
    {
        UserCode = code, FullName = code, Email = $"{code}@x.vn", PasswordHash = "x", Role = role
    };

    // Đợt đang diễn ra: GV1 hướng dẫn (đã gửi 1 đề tài), GV2 chỉ phản biện, GV3 chỉ hội đồng.
    private void Seed(ApplicationDbContext db)
    {
        db.Users.AddRange(_staff, _supervisor, _reviewer, _committee, _withTopic, _rejected, _pending, _none);
        var round = new ThesisRound
        {
            Name = "Đợt nhắc", NormalizedName = "đợt nhắc", Program = "Văn bằng 1", PeriodLabel = "K",
            Status = RoundStatus.Running, LecturerLoadMin = 2, LecturerLoadMax = 5
        };
        round.Milestones = RoundRules.OrderedKeys
            .Select(k => new RoundMilestone { RoundId = round.Id, Key = k, NotifyAudience = NotifyAudience.All }).ToList();
        _roundId = round.Id;
        db.ThesisRounds.Add(round);
        db.RoundParticipants.AddRange(
            Member(_supervisor, ParticipantKind.Lecturer, true, false, false),
            Member(_reviewer, ParticipantKind.Lecturer, false, true, false),
            Member(_committee, ParticipantKind.Lecturer, false, false, true),
            Member(_withTopic, ParticipantKind.Student),
            Member(_rejected, ParticipantKind.Student),
            Member(_pending, ParticipantKind.Student),
            Member(_none, ParticipantKind.Student));
        Topic(db, 1, TopicSource.Lecturer, TopicStatus.Registered, _withTopic);
        Topic(db, 2, TopicSource.StudentProposal, TopicStatus.Rejected, _rejected);
        Topic(db, 3, TopicSource.StudentProposal, TopicStatus.PendingApproval, _pending);
        db.SaveChanges();

        RoundParticipant Member(User user, ParticipantKind kind, bool s = false, bool r = false, bool c = false) =>
            new() { RoundId = round.Id, UserId = user.Id, Kind = kind, IsSupervisor = s, IsReviewer = r, IsCommittee = c };
    }

    private void Topic(ApplicationDbContext db, int number, TopicSource source, TopicStatus status, User student)
    {
        var group = new ThesisGroup { RoundId = _roundId, RepresentativeId = student.Id };
        group.Members.Add(new GroupMember { GroupId = group.Id, RoundId = _roundId, StudentId = student.Id });
        db.ThesisGroups.Add(group);
        db.ThesisTopics.Add(new ThesisTopic
        {
            RoundId = _roundId, Number = number, Title = $"Đề tài {number}", Field = "x", Description = "x",
            SupervisorId = _supervisor.Id, Source = source, Status = status, GroupId = group.Id
        });
    }

    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action)
    {
        using var scope = _provider.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private Task SetMilestone(MilestoneKey key, string? start, string end, int remind,
        NotifyAudience audience = NotifyAudience.All) => Db(async db =>
    {
        var m = await db.RoundMilestones.SingleAsync(x => x.RoundId == _roundId && x.Key == key);
        m.StartDate = start is null ? null : DateOnly.Parse(start);
        m.EndDate = DateOnly.Parse(end);
        m.RemindDaysBefore = remind;
        m.NotifyAudience = audience;
        return await db.SaveChangesAsync();
    });

    private Task SetRound(Action<ThesisRound> change) => Db(async db =>
    {
        change(await db.ThesisRounds.SingleAsync(r => r.Id == _roundId));
        return await db.SaveChangesAsync();
    });

    private Task<List<Guid>> Recipients() =>
        Db(db => db.Notifications.Select(n => n.RecipientUserId).ToListAsync());

    private Task<int> RunJob() => Send(new SendDueMilestoneRemindersCommand());

    private static void AssertSame(IEnumerable<User> expected, IEnumerable<Guid> actual) =>
        Assert.Equal(expected.Select(u => u.Id).Order(), actual.Order());

    [Fact]
    public async Task MilestoneReminderGoesToTheAudienceOnceWithinTheWindow()
    {
        await SetMilestone(MilestoneKey.Outline, "2026-09-20", "2026-10-05", 3);

        // 01/10: còn 4 ngày, chưa tới hạn nhắc.
        Assert.Equal(0, await RunJob());

        _clock.Advance(TimeSpan.FromDays(1));
        // Đề cương: sinh viên và giảng viên hướng dẫn.
        Assert.Equal(5, await RunJob());
        AssertSame([_supervisor, _withTopic, _rejected, _pending, _none], await Recipients());
        var first = await Db(db => db.Notifications.FirstAsync());
        Assert.Equal(NotificationKinds.Deadline, first.Kind);
        Assert.Null(first.SenderUserId);
        Assert.Contains("05/10/2026", first.Text);

        Assert.Equal(0, await RunJob());
        _clock.Advance(TimeSpan.FromDays(3));
        Assert.Equal(0, await RunJob());
        Assert.Equal(5, (await Recipients()).Count);
    }

    // Một lượt (đợt, mốc) lỗi không được kéo theo các lượt còn lại.
    [Fact]
    public async Task OneFailingMilestoneBatchDoesNotStopTheOthers()
    {
        await SetMilestone(MilestoneKey.Outline, null, "2026-10-02", 1, NotifyAudience.Students);
        await SetMilestone(MilestoneKey.Midterm, null, "2026-10-02", 1, NotifyAudience.Students);
        await SetMilestone(MilestoneKey.Final, null, "2026-10-02", 1, NotifyAudience.Students);
        _fault.Key = "milestone:outline";

        Assert.Equal(8, await RunJob());
        Assert.Equal(8, (await Recipients()).Count);
        Assert.False(await Db(db => db.ReminderDispatches.AnyAsync(d => d.Key == "milestone:outline")));

        // Hết lỗi thì lượt sau gửi bù đúng mốc bị lỡ.
        _fault.Key = null;
        Assert.Equal(4, await RunJob());
    }

    [Fact]
    public async Task FailedSendLeavesNothingTrackedForTheNextBatch()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        _fault.Key = "x";
        var dispatch = new ReminderDispatch
        {
            RoundId = _roundId, Key = "x", DueDate = new DateOnly(2026, 10, 1), RecipientUserId = _none.Id
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scope.ServiceProvider.GetRequiredService<IReminderRepository>().TrySendAsync([dispatch], []));

        Assert.Empty(db.ChangeTracker.Entries());
    }

    // QA-16: người khác vừa gửi cho một phần lô thì phần còn lại vẫn phải nhận, không ai nhận hai lần.
    [Fact]
    public async Task OverlappingBatchStillSendsToTheRecipientsNotYetReminded()
    {
        ReminderDispatch Dispatch(User u) => new()
        {
            RoundId = _roundId, Key = "x", DueDate = new DateOnly(2026, 10, 1), RecipientUserId = u.Id
        };
        Notification Notice(User u) => new()
        {
            RecipientUserId = u.Id, Kind = NotificationKinds.Deadline, Text = "x", Href = "/", CreatedAt = DateTime.UtcNow
        };
        async Task<IReadOnlyList<Guid>> TrySend(params User[] users)
        {
            using var scope = _provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IReminderRepository>()
                .TrySendAsync(users.Select(Dispatch).ToList(), users.Select(Notice).ToList());
        }

        AssertSame([_none], await TrySend(_none));
        AssertSame([_pending], await TrySend(_none, _pending));
        Assert.Empty(await TrySend(_none, _pending));

        AssertSame([_none, _pending], await Recipients());
        Assert.Equal(2, await Db(db => db.ReminderDispatches.CountAsync()));
    }

    // Hai yêu cầu cùng lưu mặc định lần đầu cho một chương trình: yêu cầu sau cập nhật dòng đã có, không lỗi 500.
    [Fact]
    public async Task FirstSaveRaceOnProgramDefaultsUpdatesTheExistingRow()
    {
        using var scope = _provider.CreateScope();
        var rounds = scope.ServiceProvider.GetRequiredService<IRoundRepository>();
        await rounds.StageProgramGroupSizeAsync("Thạc sĩ", 1, _staff.Id, _clock.GetUtcNow().UtcDateTime);
        await Db(async db =>
        {
            db.ProgramRoundDefaults.Add(new ProgramRoundDefaults { Program = "Thạc sĩ", MaxGroupSize = 2, WeightChair = 5 });
            return await db.SaveChangesAsync();
        });

        await rounds.SaveAsync();

        var saved = await Db(db => db.ProgramRoundDefaults.SingleAsync(d => d.Program == "Thạc sĩ"));
        Assert.Equal((1, 5m), (saved.MaxGroupSize, saved.WeightChair));
    }

    // B10: cảnh báo Giáo vụ khi nhóm quá hạn nộp báo cáo cuối kỳ hiệu lực mà chưa có bản Final.
    private async Task FinalDue(string end, string? lateEnd = null)
    {
        await SetMilestone(MilestoneKey.Final, "2026-09-01", end, 0);
        await Db(async db =>
        {
            var m = await db.RoundMilestones.SingleAsync(x => x.RoundId == _roundId && x.Key == MilestoneKey.Final);
            m.AllowLate = lateEnd is not null;
            m.LateEndDate = lateEnd is null ? null : DateOnly.Parse(lateEnd);
            (await db.ThesisTopics.SingleAsync(t => t.RoundId == _roundId && t.Number == 1)).Status = TopicStatus.InProgress;
            return await db.SaveChangesAsync();
        });
    }

    private Task Submit(SubmissionKind kind) => Db(async db =>
    {
        var topic = await db.ThesisTopics.SingleAsync(t => t.RoundId == _roundId && t.Number == 1);
        db.TopicSubmissions.Add(new TopicSubmission
        {
            TopicId = topic.Id, Kind = kind, VersionNo = 1, ObjectKey = "k", FileName = "f.pdf", SubmittedById = _withTopic.Id
        });
        return await db.SaveChangesAsync();
    });

    [Fact]
    public async Task FinalOverdueAlertWaitsForTheLastDayInVietnamTimeAndGoesOnlyToStaff()
    {
        await FinalDue("2026-10-01");
        // 23:59 ngày cuối (16:59 UTC) vẫn nộp được.
        _clock.Set(new DateTimeOffset(2026, 10, 1, 16, 59, 0, TimeSpan.Zero));
        Assert.Equal(0, await RunJob());

        // 00:00 ngày kế (17:00 UTC) là quá hạn.
        _clock.Set(new DateTimeOffset(2026, 10, 1, 17, 0, 0, TimeSpan.Zero));
        Assert.Equal(1, await RunJob());
        AssertSame([_staff], await Recipients());
        var notice = await Db(db => db.Notifications.SingleAsync());
        Assert.Equal(NotificationKinds.Deadline, notice.Kind);
        Assert.Contains("DT-001", notice.Text);
        Assert.Contains("01/10/2026", notice.Text);

        // Chạy lại, kể cả hôm sau: không gửi trùng cho cùng (nhóm, hạn).
        Assert.Equal(0, await RunJob());
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(0, await RunJob());
        Assert.Single(await Recipients());
    }

    [Fact]
    public async Task FinalOverdueAlertSkipsGroupsWithAFinalReportButNotMidtermOnly()
    {
        await FinalDue("2026-09-30");
        await Submit(SubmissionKind.Midterm);
        Assert.Equal(1, await RunJob());

        await Db(db => db.Notifications.ExecuteDeleteAsync());
        await Db(db => db.ReminderDispatches.ExecuteDeleteAsync());
        await Submit(SubmissionKind.Final);
        Assert.Equal(0, await RunJob());
    }

    [Fact]
    public async Task FinalOverdueAlertWaitsForTheLateDeadlineWhenLateSubmissionIsOn()
    {
        await FinalDue("2026-09-28", "2026-10-01");
        Assert.Equal(0, await RunJob());

        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(1, await RunJob());
        Assert.Contains("01/10/2026", (await Db(db => db.Notifications.SingleAsync())).Text);
    }

    private sealed class FailingSave : SaveChangesInterceptor
    {
        public string? Key { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Key is not null && eventData.Context!.ChangeTracker.Entries<ReminderDispatch>()
                    .Any(e => e.State == EntityState.Added && e.Entity.Key == Key))
                throw new InvalidOperationException("Lỗi giả lập khi lưu.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task MilestoneReminderUsesTheVietnamDate()
    {
        await SetMilestone(MilestoneKey.Outline, null, "2026-10-03", 1, NotifyAudience.Students);

        // 16:59 UTC ngày 01/10 vẫn là 01/10 ở Việt Nam.
        _clock.Set(new DateTimeOffset(2026, 10, 1, 16, 59, 0, TimeSpan.Zero));
        Assert.Equal(0, await RunJob());
        _clock.Set(new DateTimeOffset(2026, 10, 1, 17, 0, 0, TimeSpan.Zero));
        Assert.Equal(4, await RunJob());
    }

    [Fact]
    public async Task ExpiredNoReminderAndNotRunningRoundsSendNothing()
    {
        await SetMilestone(MilestoneKey.Outline, null, "2026-09-30", 7);
        await SetMilestone(MilestoneKey.Midterm, null, "2026-10-02", 0);
        Assert.Equal(0, await RunJob());

        await SetMilestone(MilestoneKey.Final, null, "2026-10-02", 3);
        await SetRound(r => r.Status = RoundStatus.Draft);
        Assert.Equal(0, await RunJob());
        await SetRound(r => r.Status = RoundStatus.Finished);
        Assert.Equal(0, await RunJob());
        Assert.Empty(await Recipients());
    }

    [Fact]
    public async Task ChangedDeadlineRemindsAgainForTheNewDateOnly()
    {
        await SetMilestone(MilestoneKey.ReviewSchedule, null, "2026-10-02", 1, NotifyAudience.Lecturers);
        Assert.Equal(1, await RunJob());
        AssertSame([_reviewer], await Recipients());

        await SetMilestone(MilestoneKey.ReviewSchedule, null, "2026-10-10", 1, NotifyAudience.Lecturers);
        Assert.Equal(0, await RunJob());
        _clock.Set(new DateTimeOffset(2026, 10, 9, 3, 0, 0, TimeSpan.Zero));
        Assert.Equal(1, await RunJob());
        Assert.Equal(0, await RunJob());
    }

    [Fact]
    public async Task DisabledAccountsAreNotReminded()
    {
        await SetMilestone(MilestoneKey.Outline, null, "2026-10-02", 1, NotifyAudience.Students);
        await Db(db => db.Users.Where(u => u.Id == _none.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false)));

        Assert.Equal(3, await RunJob());
        AssertSame([_withTopic, _rejected, _pending], await Recipients());
    }

    [Fact]
    public async Task ChangingTheReminderDaysDoesNotResendForTheSameDeadline()
    {
        await SetMilestone(MilestoneKey.Outline, null, "2026-10-02", 1, NotifyAudience.Students);
        Assert.Equal(4, await RunJob());

        await SetMilestone(MilestoneKey.Outline, null, "2026-10-02", 5, NotifyAudience.Students);
        Assert.Equal(0, await RunJob());
    }

    [Fact]
    public async Task LecturerRecipientsFollowTheRoleOfTheMilestone()
    {
        await SetMilestone(MilestoneKey.DefenseSchedule, null, "2026-10-02", 1, NotifyAudience.Lecturers);
        Assert.Equal(1, await RunJob());
        AssertSame([_committee], await Recipients());

        await SetMilestone(MilestoneKey.Grading, null, "2026-10-02", 1, NotifyAudience.Lecturers);
        Assert.Equal(3, await RunJob());
    }

    [Fact]
    public async Task UnassignedStudentReminderComputesRecipientsAndRunsOncePerDay()
    {
        var result = await Send(new RemindUnassignedStudentsCommand(_roundId, _staff.Id));
        Assert.Equal(RoundResultStatus.Ok, result.Status);
        Assert.Equal(2, result.Response.Data!.Sent);
        AssertSame([_rejected, _none], await Recipients());

        var again = await Send(new RemindUnassignedStudentsCommand(_roundId, _staff.Id));
        Assert.Equal(RoundResultStatus.Conflict, again.Status);
        Assert.Equal(ReminderRules.AlreadyRemindedMessage, again.Response.Message);

        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(RoundResultStatus.Ok, (await Send(new RemindUnassignedStudentsCommand(_roundId, _staff.Id))).Status);
        Assert.Equal(4, (await Recipients()).Count);
    }

    [Fact]
    public async Task ManualRemindersNeedARunningRound()
    {
        await SetRound(r => r.Status = RoundStatus.Finished);
        Assert.Equal(RoundResultStatus.Conflict, (await Send(new RemindUnassignedStudentsCommand(_roundId, _staff.Id))).Status);
        Assert.Equal(RoundResultStatus.Conflict, (await Send(new RemindLecturersBelowMinCommand(_roundId, _staff.Id))).Status);
        Assert.Equal(RoundResultStatus.NotFound, (await Send(new RemindUnassignedStudentsCommand(Guid.NewGuid(), _staff.Id))).Status);
        Assert.Empty(await Recipients());
    }

    [Fact]
    public async Task BelowMinimumReminderOnlyWhileTopicSubmissionIsOpen()
    {
        async Task<RoundResultStatus> Remind() =>
            (await Send(new RemindLecturersBelowMinCommand(_roundId, _staff.Id))).Status;

        await SetMilestone(MilestoneKey.TopicSubmission, "2026-10-02", "2026-10-05", 0);
        Assert.Equal(RoundResultStatus.Conflict, await Remind());
        await SetMilestone(MilestoneKey.TopicSubmission, "2026-09-01", "2026-09-30", 0);
        Assert.Equal(RoundResultStatus.Conflict, await Remind());
        await SetMilestone(MilestoneKey.TopicSubmission, "2026-09-01", "2026-10-01", 0);
        await SetRound(r => r.TopicsPublishedAt = new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(RoundResultStatus.Conflict, await Remind());
        await SetRound(r => r.TopicsPublishedAt = null);

        // Chỉ giảng viên hướng dẫn dưới mức; đề tài sinh viên đề xuất không tính (1/2).
        Assert.Equal(RoundResultStatus.Ok, await Remind());
        AssertSame([_supervisor], await Recipients());
        Assert.Contains("1/2", await Db(db => db.Notifications.Select(n => n.Text).SingleAsync()));
        Assert.Equal(RoundResultStatus.Conflict, await Remind());
    }

    [Fact]
    public async Task BelowMinimumReminderRefusedWhenNobodyIsBelow()
    {
        await SetMilestone(MilestoneKey.TopicSubmission, "2026-09-01", "2026-10-01", 0);
        await SetRound(r => r.LecturerLoadMin = 1);
        var result = await Send(new RemindLecturersBelowMinCommand(_roundId, _staff.Id));
        Assert.Equal(RoundResultStatus.Conflict, result.Status);
        Assert.Equal(ReminderRules.NobodyBelowMinMessage, result.Response.Message);
    }

    [Fact]
    public async Task NewRoundGetsReminderDefaultsAndSavedMilestonesKeepThem()
    {
        var created = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt mới", Program = "Văn bằng 1", PeriodLabel = "K"
        }))).Response.Data!;
        Assert.All(created.Milestones, m => Assert.Equal(m.Key == "final" ? 7 : 3, m.RemindDaysBefore));

        var input = new RoundMilestonesInputDto
        {
            Milestones = created.Milestones.Select(m => new RoundMilestoneInputDto
            {
                Key = m.Key, NotifyAudience = m.NotifyAudience,
                RemindDaysBefore = m.Key == "outline" ? 0 : m.Key == "midterm" ? 1 : null
            }).ToList()
        };
        var saved = (await Send(new UpdateRoundMilestonesCommand(created.Id, input))).Response.Data!;
        int Days(string key) => saved.Milestones.Single(m => m.Key == key).RemindDaysBefore;
        Assert.Equal((0, 1, 7, 3), (Days("outline"), Days("midterm"), Days("final"), Days("grading")));

        var copy = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt sao", Program = "Văn bằng 1", PeriodLabel = "K", CopyFromId = created.Id.ToString()
        }))).Response.Data!;
        Assert.Equal(0, copy.Milestones.Single(m => m.Key == "outline").RemindDaysBefore);

        input.Milestones[0].RemindDaysBefore = 2;
        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            Send(new UpdateRoundMilestonesCommand(created.Id, input)));
    }

    [Fact]
    public async Task GroupSizeDefaultIsSavedOnlyWhenAskedAndGradingDefaultKeepsIt()
    {
        async Task<Guid> Create(string name) => (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = name, Program = "Thạc sĩ", PeriodLabel = "K"
        }))).Response.Data!.Id;
        Task<RoundResult<RoundDto>> Update(Guid id, string name, int size, bool asDefault) =>
            Send(new UpdateRoundCommand(id, new RoundInfoDto
            {
                Name = name, Program = "Thạc sĩ", PeriodLabel = "K", MaxGroupSize = size,
                SaveGroupSizeAsProgramDefault = asDefault
            }, _staff.Id));
        async Task<int> SizeOfNewRound(string name) =>
            (await Send(new GetRoundQuery(await Create(name)))).Response.Data!.MaxGroupSize;

        var a = await Create("A");
        await Update(a, "A", 1, false);
        Assert.Equal(2, await SizeOfNewRound("B"));

        await Update(a, "A", 1, true);
        Assert.Equal(1, await SizeOfNewRound("C"));

        // Lưu mặc định điểm từ đợt khác không ghi đè số sinh viên mặc định.
        var d = await Create("D");
        await Update(d, "D", 2, false);
        await Send(new UpdateRoundGradingCommand(d, new UpdateRoundGradingDto { SaveAsProgramDefault = true }));
        var defaults = (await Send(new GetProgramDefaultsQuery("Thạc sĩ"))).Data!;
        Assert.Equal(1, defaults.MaxGroupSize);
    }
}
