using Backend.Application;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using FluentValidation;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// P03-S01: ma trận quyền – trạng thái – trường sửa của đề tài giảng viên, công bố và
// xem của sinh viên, trên repository EF Core thật (SQLite trong bộ nhớ).
public sealed class TopicWorkflowTests : IDisposable
{
    // Mốc "GV gửi đề tài" 2026-09-01..06, "SV đăng ký" 2026-09-08..13 (Dated()).
    private static readonly DateTimeOffset BeforeSubmission = new(2026, 8, 30, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DuringSubmission = new(2026, 9, 2, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AfterRegistration = new(2026, 9, 14, 3, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(DuringSubmission);

    public TopicWorkflowTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<INotificationRepository, Backend.Infrastructure.Repositories.Notifications.NotificationRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    [Fact]
    public async Task PublicArchiveReturnsOnlyCompletedTopicsWithBasicFields()
    {
        var world = await OpenRound();
        var completed = await Submit(world, title: "Khóa luận công khai");
        await Submit(world, title: "Khóa luận đang thực hiện");
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.ThesisTopics.SingleAsync(topic => topic.Id == completed.Id)).Status = TopicStatus.Completed;
            await db.SaveChangesAsync();
        }

        var items = await Send(new SearchCompletedTopicsQuery("CÔNG KHAI"));
        Assert.Single(items);
        Assert.Equal(completed.Id, items[0].Id);
        Assert.Equal("Khóa luận công khai", items[0].Title);
        Assert.DoesNotContain(items, topic => topic.Title == "Khóa luận đang thực hiện");
    }

    private async Task<Guid> Seed(UserRole role, string code)
    {
        using var scope = _provider.CreateScope();
        return await RoundWorkflowTests.SeedUser(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            role, code, $"Người {code}", role == UserRole.Student ? "KTPM2023" : "CNPM");
    }

    private sealed record World(
        Guid RoundId,
        Guid Lecturer,
        Guid OtherLecturer,
        Guid Student,
        Guid Partner,
        string PartnerCode,
        Guid Outsider);

    // Đợt đang diễn ra có hai GV, một SV; thêm một GV và một SV không thuộc đợt.
    private async Task<World> OpenRound(int loadMin = 0, int loadMax = 0)
    {
        var suffix = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var lecturer = await Seed(UserRole.Lecturer, $"GV{suffix}A");
        var other = await Seed(UserRole.Lecturer, $"GV{suffix}B");
        var studentCode = $"SV{suffix}A";
        var partnerCode = $"SV{suffix}B";
        var student = await Seed(UserRole.Student, studentCode);
        var partner = await Seed(UserRole.Student, partnerCode);
        var outsider = await Seed(UserRole.Lecturer, $"GV{suffix}C");
        var created = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = $"Đợt đề tài {suffix}", Program = "Văn bằng 1", PeriodLabel = "HK1"
        }))).Response.Data!;
        if (loadMax > 0)
            await Send(new UpdateRoundCommand(created.Id, new RoundInfoDto
            {
                Name = created.Name, Program = created.Program, PeriodLabel = created.PeriodLabel,
                LecturerLoadMin = loadMin, LecturerLoadMax = loadMax
            }));
        await Send(new UpdateRoundMilestonesCommand(created.Id, Dated()));
        await Send(new AddParticipantsCommand(created.Id, "lecturers", [$"GV{suffix}A", $"GV{suffix}B"]));
        await Send(new AddParticipantsCommand(created.Id, "students", [studentCode, partnerCode]));
        var opened = await Send(new OpenRoundCommand(created.Id));
        Assert.Equal(RoundResultStatus.Ok, opened.Status);
        return new World(created.Id, lecturer, other, student, partner, partnerCode, outsider);
    }

    private static RoundMilestonesInputDto Dated()
    {
        var start = new DateOnly(2026, 9, 1);
        return new RoundMilestonesInputDto
        {
            Milestones = RoundRules.OrderedKeys.Select((key, i) => new RoundMilestoneInputDto
            {
                Key = RoundRules.KeyName(key),
                StartDate = start.AddDays(i * 7).ToString("yyyy-MM-dd"),
                EndDate = start.AddDays(i * 7 + 5).ToString("yyyy-MM-dd"),
                NotifyAudience = "Tất cả",
                AllowLate = ThesisRound.HasLateToggle(key) ? true : null,
                // PDR-041: mốc bật nộp trễ phải có hạn trễ sau hạn thường.
                LateEndDate = ThesisRound.HasLateToggle(key) ? start.AddDays(i * 7 + 6).ToString("yyyy-MM-dd") : null
            }).ToList()
        };
    }

    private static TopicInputDto Input(Guid roundId, string title = "Hệ thống gợi ý khóa học") => new()
    {
        RoundId = roundId,
        Title = $"  {title}  ",
        Field = "Trí tuệ nhân tạo",
        Description = "Xây dựng hệ thống gợi ý dựa trên lịch sử học tập.",
        Requirements = "Biết Python"
    };

    private async Task<TopicDto> Submit(World w, Guid? lecturer = null, string title = "Hệ thống gợi ý khóa học")
    {
        var result = await Send(new CreateTopicCommand(lecturer ?? w.Lecturer, Input(w.RoundId, title)));
        Assert.Equal(TopicResultStatus.Created, result.Status);
        return result.Response.Data!;
    }

    // Đồng hồ chạy thêm một phút để lịch sử công bố đứng sau lịch sử gửi.
    private Task<RoundResult<RoundDto>> Publish(World w)
    {
        _clock.PassSubmissionDeadline();
        _clock.Advance(TimeSpan.FromMinutes(1));
        return Send(new PublishRoundTopicsCommand(w.RoundId));
    }

    private static TopicInputDto Edit(TopicDto t, Action<TopicInputDto> change)
    {
        var input = new TopicInputDto
        {
            RoundId = t.RoundId, Title = t.Title, Field = t.Field, Description = t.Description, Requirements = t.Requirements
        };
        change(input);
        return input;
    }

    [Fact]
    public async Task LecturerSubmitsATopicWithCodeHistoryAndFullEditRightsBeforePublishing()
    {
        var w = await OpenRound();

        var topic = await Submit(w);

        Assert.Equal("DT-001", topic.Code);
        Assert.Equal("Hệ thống gợi ý khóa học", topic.Title);
        Assert.Equal("Chưa đăng ký", topic.Status);
        Assert.Equal("GV công bố", topic.Source);
        Assert.Equal(w.Lecturer, topic.Supervisor.Id);
        Assert.Equal("all", topic.CanEdit);
        Assert.True(topic.CanDelete);
        Assert.Equal("DT-002", (await Submit(w, title: "Đề tài thứ hai")).Code);

        var detail = (await Send(new GetTopicQuery(topic.Id, w.Lecturer, ViewerRole.Lecturer))).Response.Data!;
        var created = Assert.Single(detail.History);
        Assert.Equal("Gửi đề tài", created.Action);
        Assert.StartsWith("Người GV", created.Actor);
    }

    [Fact]
    public async Task FieldsAreRequiredAndBounded()
    {
        var w = await OpenRound();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateTopicCommand(w.Lecturer,
            new TopicInputDto { RoundId = w.RoundId, Title = " ", Field = "", Description = "", Requirements = new string('x', 2001) })));
        var messages = ex.Errors.Select(e => e.ErrorMessage).ToList();
        Assert.Contains("Nhập tên đề tài.", messages);
        Assert.Contains("Chọn lĩnh vực.", messages);
        Assert.Contains("Nhập mô tả đề tài.", messages);
        Assert.Contains("Yêu cầu tối đa 2000 ký tự.", messages);
    }

    [Fact]
    public async Task OnlyLecturersOfARunningRoundSubmitFromTheStartOfTheSubmissionMilestone()
    {
        var w = await OpenRound();

        Assert.Equal(TopicResultStatus.Forbidden, (await Send(new CreateTopicCommand(w.Outsider, Input(w.RoundId)))).Status);

        _clock.Set(BeforeSubmission);
        var early = await Send(new CreateTopicCommand(w.Lecturer, Input(w.RoundId)));
        Assert.Equal(TopicResultStatus.Conflict, early.Status);
        Assert.Equal("Chưa đến thời gian gửi đề tài (từ 01/09/2026).", early.Response.Message);

        // Hạn gửi hết 23:59 ngày 06/09 giờ Việt Nam (PDR-048): đúng biên vẫn gửi được, sang 00:00 ngày 07/09 khóa cả
        // thêm/sửa/xóa dù Giáo vụ chưa công bố.
        _clock.Set(new DateTimeOffset(2026, 9, 6, 16, 59, 0, TimeSpan.Zero));
        var topic = await Submit(w);
        Assert.Equal("all", (await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!.Items[0].CanEdit);
        _clock.Set(new DateTimeOffset(2026, 9, 6, 17, 0, 0, TimeSpan.Zero));
        var mine = (await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!;
        Assert.False(mine.Round.CanSubmit);
        Assert.Equal(TopicRules.SubmissionClosedMessage, mine.Round.SubmitBlockedReason);
        Assert.Equal("none", mine.Items[0].CanEdit);
        Assert.False(mine.Items[0].CanDelete);
        var late = await Send(new CreateTopicCommand(w.Lecturer, Input(w.RoundId, "Đề tài muộn")));
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.SubmissionClosedMessage), (late.Status, late.Response.Message));
        var edit = await Send(new UpdateTopicCommand(w.Lecturer, topic.Id, Edit(topic, i => i.Description = "Sửa muộn")));
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.SubmissionClosedMessage), (edit.Status, edit.Response.Message));
        var delete = await Send(new DeleteTopicCommand(w.Lecturer, topic.Id));
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.SubmissionClosedMessage), (delete.Status, delete.Response.Message));
        Assert.Single((await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!.Items);

        await Send(new FinishRoundCommand(w.RoundId));
        // Đợt còn đề tài chưa kết thúc nên không kết thúc được (PDR-031).
        var finished = await Send(new GetRoundQuery(w.RoundId, null));
        Assert.Equal("Đang diễn ra", finished.Response.Data!.Status);
    }

    [Fact]
    public async Task OnlyTheSupervisorEditsOrDeletesTheTopic()
    {
        var w = await OpenRound();
        var topic = await Submit(w);

        var edit = await Send(new UpdateTopicCommand(w.OtherLecturer, topic.Id, Edit(topic, i => i.Title = "Đổi tên")));
        var delete = await Send(new DeleteTopicCommand(w.OtherLecturer, topic.Id));

        Assert.Equal(TopicResultStatus.Forbidden, edit.Status);
        Assert.Equal(TopicResultStatus.Forbidden, delete.Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new DeleteTopicCommand(w.Lecturer, Guid.NewGuid()))).Status);
    }

    [Fact]
    public async Task BeforePublishingEveryFieldCanChangeAndHistoryKeepsBeforeAndAfter()
    {
        var w = await OpenRound();
        var topic = await Submit(w);
        _clock.Advance(TimeSpan.FromMinutes(1));

        var result = await Send(new UpdateTopicCommand(w.Lecturer, topic.Id, Edit(topic, i =>
        {
            i.Title = "Tên mới";
            i.Field = "Khoa học dữ liệu";
        })));

        Assert.Equal(TopicResultStatus.Ok, result.Status);
        Assert.Equal("Tên mới", result.Response.Data!.Title);
        var history = (await Send(new GetTopicQuery(topic.Id, w.Lecturer, ViewerRole.Lecturer))).Response.Data!.History;
        Assert.Equal("Sửa đề tài", history[0].Action);
        Assert.Contains("Tên đề tài: Hệ thống gợi ý khóa học → Tên mới", history[0].Detail);
        Assert.Contains("Lĩnh vực: Trí tuệ nhân tạo → Khoa học dữ liệu", history[0].Detail);

        // Không đổi gì thì không ghi thêm lịch sử.
        await Send(new UpdateTopicCommand(w.Lecturer, topic.Id, Edit(result.Response.Data!, _ => { })));
        Assert.Equal(2, (await Send(new GetTopicQuery(topic.Id, w.Lecturer, ViewerRole.Lecturer))).Response.Data!.History.Count);

        Assert.Equal(TopicResultStatus.Ok, (await Send(new DeleteTopicCommand(w.Lecturer, topic.Id))).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new GetTopicQuery(topic.Id, w.Lecturer, ViewerRole.Lecturer))).Status);
    }

    [Fact]
    public async Task PublishingNeedsAtLeastOneTopicAndRecordsHistory()
    {
        var w = await OpenRound();

        var empty = await Publish(w);
        Assert.Equal(RoundResultStatus.Conflict, empty.Status);
        Assert.Equal("Đợt chưa có đề tài nào để công bố.", empty.Response.Message);
        _clock.Set(DuringSubmission);

        var topic = await Submit(w);
        Assert.Equal(RoundResultStatus.Ok, (await Publish(w)).Status);

        var history = (await Send(new GetTopicQuery(topic.Id, Guid.Empty, ViewerRole.AcademicAffairs))).Response.Data!.History;
        Assert.Equal("Công bố danh sách đề tài", history[0].Action);
        Assert.Equal("Trạng thái", history[0].Category);
    }

    [Fact]
    public async Task AfterPublishingTheSupervisorOnlyViewsEveryTopic()
    {
        var w = await OpenRound();
        var topic = await Submit(w);
        await Publish(w);

        var mine = (await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!;
        Assert.False(mine.Round.CanSubmit);
        Assert.Equal("none", mine.Items[0].CanEdit);
        Assert.False(mine.Items[0].CanDelete);

        var add = await Send(new CreateTopicCommand(w.Lecturer, Input(w.RoundId, "Đề tài muộn")));
        Assert.Equal(TopicResultStatus.Conflict, add.Status);
        Assert.Equal("Danh sách đề tài đã công bố nên không thêm đề tài mới.", add.Response.Message);

        var delete = await Send(new DeleteTopicCommand(w.Lecturer, topic.Id));
        Assert.Equal(TopicResultStatus.Conflict, delete.Status);

        // Sau công bố GV chỉ xem (PDR-048/053): không sửa tên, lĩnh vực, mô tả hay yêu cầu.
        foreach (var change in new Action<TopicInputDto>[]
                 { i => i.Title = "Đổi tên", i => i.Field = "Mạng máy tính", i => i.Description = "Mô tả mới", i => i.Requirements = null })
        {
            var locked = await Send(new UpdateTopicCommand(w.Lecturer, topic.Id, Edit(topic, change)));
            Assert.Equal((TopicResultStatus.Conflict, TopicRules.PublishedReadOnlyMessage), (locked.Status, locked.Response.Message));
        }
        var other = await Send(new UpdateTopicCommand(w.OtherLecturer, topic.Id, Edit(topic, i => i.Description = "Sửa hộ")));
        Assert.Equal(TopicResultStatus.Forbidden, other.Status);
    }

    [Fact]
    public async Task TopicsWithAGroupCannotBeEditedOrDeleted()
    {
        var w = await OpenRound();
        var topic = await Submit(w);
        await Publish(w);
        await SetStatus(topic.Id, TopicStatus.Registered);

        var edit = await Send(new UpdateTopicCommand(w.Lecturer, topic.Id, Edit(topic, i => i.Description = "Đổi")));
        Assert.Equal(TopicResultStatus.Conflict, edit.Status);
        Assert.Equal(TopicRules.PublishedReadOnlyMessage, edit.Response.Message);
        var mine = (await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!;
        Assert.Equal("none", mine.Items[0].CanEdit);
    }

    [Fact]
    public async Task LoadAboveTheMaximumOnlyWarns()
    {
        var w = await OpenRound(loadMin: 1, loadMax: 2);
        await Submit(w, title: "Một");
        await Submit(w, title: "Hai");

        var third = await Send(new CreateTopicCommand(w.Lecturer, Input(w.RoundId, "Ba")));

        Assert.Equal(TopicResultStatus.Created, third.Status);
        Assert.Contains("vượt mức tối đa 2 đề tài", third.Response.Message);
        var mine = (await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!;
        Assert.Equal(new LecturerLoadDto { LecturerId = w.Lecturer, Count = 3, Min = 1, Max = 2, Level = "over" }, mine.Load, LoadComparer.Instance);
        var staff = (await Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!;
        Assert.Equal("below", staff.Loads.Single(l => l.LecturerId == w.OtherLecturer).Level);
    }

    [Fact]
    public async Task StudentsSeeTopicsOnlyAfterPublishingAndOnlyInTheirRound()
    {
        var w = await OpenRound();
        await Submit(w);

        var before = await Send(new ListPublishedTopicsQuery(w.Student, w.RoundId));
        Assert.Equal(TopicResultStatus.Conflict, before.Status);
        Assert.Equal("Giáo vụ chưa công bố danh sách đề tài của đợt.", before.Response.Message);

        await Publish(w);
        var after = (await Send(new ListPublishedTopicsQuery(w.Student, w.RoundId))).Response.Data!;
        var item = Assert.Single(after.Items);
        Assert.Equal("Chưa đăng ký", item.Status);
        Assert.Equal("none", item.CanEdit);

        Assert.Equal(TopicResultStatus.Forbidden, (await Send(new ListPublishedTopicsQuery(Guid.NewGuid(), w.RoundId))).Status);
        var detail = await Send(new GetTopicQuery(item.Id, w.Student, ViewerRole.Student));
        Assert.Equal(TopicResultStatus.Ok, detail.Status);
        Assert.Empty(detail.Response.Data!.History);
    }

    [Fact]
    public async Task WhenRegistrationClosesTopicsWithoutAGroupBecomeNoGroupAndTheRoundCanFinish()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);

        _clock.Set(AfterRegistration);
        var list = (await Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!;
        Assert.Equal("Không có nhóm", list.Items[0].Status);

        var round = (await Send(new GetRoundQuery(w.RoundId, null))).Response.Data!;
        Assert.Equal(0, round.TopicSummary.PendingResultCount);
        Assert.Equal(1, round.TopicSummary.ByStatus["Không có nhóm"]);
        Assert.Equal(RoundResultStatus.Ok, (await Send(new FinishRoundCommand(w.RoundId))).Status);
    }

    [Fact]
    public async Task FinishingIsBlockedWhileTopicsAreUnsettled()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);

        var finish = await Send(new FinishRoundCommand(w.RoundId));

        Assert.Equal(RoundResultStatus.Conflict, finish.Status);
        Assert.StartsWith("Còn 1 đề tài chưa công bố kết quả.", finish.Response.Message);
    }

    [Fact]
    public async Task AProposalCanBeEditedCancelledByAnyMemberAndResubmittedWithTheSameGroup()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);
        var input = new ProposalInputDto
        {
            RoundId = w.RoundId,
            SupervisorId = w.Lecturer,
            Title = "Đề tài sinh viên đề xuất",
            Field = "Trí tuệ nhân tạo",
            Description = "Mô tả đề xuất",
            Requirements = "Biết Python",
            MemberCodes = [w.PartnerCode]
        };

        var created = await Send(new CreateProposalCommand(w.Student, input));

        Assert.Equal(TopicResultStatus.Created, created.Status);
        var first = created.Response.Data!;
        Assert.Equal("Chờ GV duyệt", first.Status);
        Assert.Equal("SV đề xuất", first.Source);
        Assert.Equal(2, first.Group.Count);
        var groupId = (await Send(new ListMyProposalsQuery(w.Student, w.RoundId))).Response.Data!.Group!.Id;

        var updated = await Send(new UpdateProposalCommand(w.Student, first.Id, new ProposalUpdateDto
        {
            SupervisorId = w.Lecturer,
            Title = "Đề tài đã sửa",
            Field = input.Field,
            Description = "Mô tả đã sửa",
            Requirements = input.Requirements
        }));
        Assert.Equal(TopicResultStatus.Ok, updated.Status);
        Assert.Equal("Đề tài đã sửa", updated.Response.Data!.Title);

        var wrongLecturer = await Send(new AcceptProposalCommand(w.OtherLecturer, first.Id));
        Assert.Equal(TopicResultStatus.Forbidden, wrongLecturer.Status);

        var cancelled = await Send(new CancelProposalCommand(w.Partner, first.Id));
        Assert.Equal(TopicResultStatus.Ok, cancelled.Status);
        Assert.Equal("Đã hủy", cancelled.Response.Data!.Status);
        Assert.Equal(w.Partner, cancelled.Response.Data.Group.Single(m => m.Representative == false).Id);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new CancelProposalCommand(w.Student, first.Id))).Status);

        var resubmitted = await Send(new CreateProposalCommand(w.Student, new ProposalInputDto
        {
            RoundId = input.RoundId,
            SupervisorId = input.SupervisorId,
            Title = input.Title,
            Field = input.Field,
            Description = input.Description,
            Requirements = input.Requirements,
            MemberCodes = []
        }));
        Assert.Equal(TopicResultStatus.Created, resubmitted.Status);
        Assert.Equal(groupId, (await Send(new ListMyProposalsQuery(w.Student, w.RoundId))).Response.Data!.Group!.Id);

        var history = (await Send(new ListMyProposalsQuery(w.Student, w.RoundId))).Response.Data!;
        Assert.Equal(2, history.Items.Count);
        var cancelledHistory = history.Items.Single(p => p.Id == first.Id);
        Assert.Equal("Đã hủy", cancelledHistory.Status);
        Assert.Contains(cancelledHistory.History, h => h.Action == "Hủy đề xuất" && h.Actor.Contains(w.PartnerCode));
    }

    [Fact]
    public async Task OnlyTheNamedSupervisorAcceptsOrRejectsAndRejectionKeepsItsReason()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);
        var proposal = (await Send(new CreateProposalCommand(w.Student, new ProposalInputDto
        {
            RoundId = w.RoundId,
            SupervisorId = w.Lecturer,
            Title = "Đề tài cần duyệt",
            Field = "Kỹ thuật phần mềm",
            Description = "Mô tả đề xuất"
        }))).Response.Data!;

        Assert.Equal(TopicResultStatus.Forbidden, (await Send(new AcceptProposalCommand(w.OtherLecturer, proposal.Id))).Status);

        var rejected = await Send(new RejectProposalCommand(w.Lecturer, proposal.Id, "Trùng với đề tài đã có."));
        Assert.Equal(TopicResultStatus.Ok, rejected.Status);
        Assert.Equal("Bị từ chối", rejected.Response.Data!.Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new CancelProposalCommand(w.Student, proposal.Id))).Status);

        var detail = (await Send(new GetTopicQuery(proposal.Id, w.Student, ViewerRole.Student))).Response.Data!;
        var decision = Assert.Single(detail.History, h => h.Action == "Từ chối đề xuất");
        Assert.Contains("Trùng với đề tài đã có.", decision.Detail);
        Assert.StartsWith("Người GV", decision.Actor);
        // P08-S01: nhóm nhận thông báo kết quả xét đề xuất (một lần, kể cả khi thao tác lặp bị chặn).
        var notices = (await Send(new Backend.Application.Notifications.ListMyNotificationsQuery(w.Student))).Data!;
        var notice = Assert.Single(notices, n => n.Text.Contains("từ chối đề xuất"));
        Assert.Equal(NotificationKinds.Reject, notice.Kind);
        Assert.Equal($"/sv/dot/{w.RoundId}?tab=de-xuat", notice.Href);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RejectProposalCommand(w.Lecturer, proposal.Id, "Lặp lại"))).Status);
        Assert.Single((await Send(new Backend.Application.Notifications.ListMyNotificationsQuery(w.Student))).Data!,
            n => n.Text.Contains("từ chối đề xuất"));
    }

    [Fact]
    public async Task ProposalSupervisorListContainsOnlyLecturersOfTheStudentsRound()
    {
        var w = await OpenRound();

        var list = await Send(new ListProposalSupervisorsQuery(w.Student, w.RoundId));

        Assert.Equal(TopicResultStatus.Ok, list.Status);
        Assert.Equal(new[] { w.Lecturer, w.OtherLecturer }.Order(), list.Response.Data!.Select(person => person.Id).Order());
        Assert.Equal(TopicResultStatus.Forbidden,
            (await Send(new ListProposalSupervisorsQuery(Guid.NewGuid(), w.RoundId))).Status);
    }

    [Fact]
    public async Task AProposalIsAcceptedExactlyOnceAndItsHistoryIsVisibleToAcademicAffairs()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);
        var proposal = (await Send(new CreateProposalCommand(w.Student, new ProposalInputDto
        {
            RoundId = w.RoundId,
            SupervisorId = w.Lecturer,
            Title = "Đề tài được chấp nhận",
            Field = "Hệ thống thông tin",
            Description = "Mô tả đề xuất"
        }))).Response.Data!;

        _clock.Advance(TimeSpan.FromMinutes(1));
        var accepted = await Send(new AcceptProposalCommand(w.Lecturer, proposal.Id));
        Assert.Equal(TopicResultStatus.Ok, accepted.Status);
        Assert.Equal("Đã đăng ký", accepted.Response.Data!.Status);
        var acceptedNotice = Assert.Single((await Send(new Backend.Application.Notifications.ListMyNotificationsQuery(w.Student))).Data!,
            n => n.Text.Contains("đã được chấp nhận"));
        Assert.Equal($"/de-tai/{proposal.Id}", acceptedNotice.Href);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new AcceptProposalCommand(w.Lecturer, proposal.Id))).Status);

        var detail = (await Send(new GetTopicQuery(proposal.Id, Guid.Empty, ViewerRole.AcademicAffairs))).Response.Data!;
        Assert.Equal(["Chấp nhận đề xuất", "Gửi đề xuất"], detail.History.Select(h => h.Action));
        Assert.StartsWith("Người GV", detail.History[0].Actor);
    }

    [Fact]
    public async Task ALecturerWithTopicsInTheRoundCannotBeRemovedFromIt()
    {
        var w = await OpenRound();
        await Submit(w);

        var removed = await Send(new RemoveParticipantCommand(w.RoundId, "lecturers", w.Lecturer));
        var other = await Send(new RemoveParticipantCommand(w.RoundId, "lecturers", w.OtherLecturer));

        Assert.Equal(RoundResultStatus.Conflict, removed.Status);
        Assert.Equal(RoundResultStatus.Ok, other.Status);
    }

    [Fact]
    public async Task AProposalSentToSeveralLecturersGoesToTheFirstWhoAcceptsAndCancelsTheOthers()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);
        var proposal = (await Send(new CreateProposalCommand(w.Student, new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorIds = [w.Lecturer, w.OtherLecturer],
            Title = "Đề xuất gửi hai GV", Field = "CNPM", Description = "Mô tả"
        }))).Response.Data!;
        foreach (var lecturer in new[] { w.Lecturer, w.OtherLecturer })
        {
            var inbox = (await Send(new ListLecturerProposalsQuery(lecturer, w.RoundId))).Response.Data!;
            Assert.Equal("Pending", Assert.Single(Assert.Single(inbox.Items).Invitations).Status);
            Assert.Contains((await Send(new Backend.Application.Notifications.ListMyNotificationsQuery(lecturer))).Data!,
                n => n.Text.Contains("mời bạn hướng dẫn"));
            // Đề xuất chưa có GV nhận thì chưa nằm trong "Đề tài của tôi".
            Assert.DoesNotContain((await Send(new ListMyTopicsQuery(lecturer, w.RoundId))).Response.Data!.Items, t => t.Id == proposal.Id);
        }

        _clock.Advance(TimeSpan.FromMinutes(1));
        var accepted = await Send(new AcceptProposalCommand(w.OtherLecturer, proposal.Id));
        Assert.Equal(TopicResultStatus.Ok, accepted.Status);
        Assert.Equal(w.OtherLecturer, accepted.Response.Data!.Supervisor.Id);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new AcceptProposalCommand(w.Lecturer, proposal.Id))).Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RejectProposalCommand(w.Lecturer, proposal.Id, null))).Status);

        var mine = (await Send(new ListMyProposalsQuery(w.Student, w.RoundId))).Response.Data!.Items.Single();
        Assert.Equal("Đã đăng ký", mine.Status);
        Assert.Equal(["Cancelled", "Accepted"], mine.Invitations.OrderBy(i => i.Lecturer.Id == w.OtherLecturer).Select(i => i.Status));
        Assert.Contains((await Send(new ListMyTopicsQuery(w.OtherLecturer, w.RoundId))).Response.Data!.Items, t => t.Id == proposal.Id);
        Assert.DoesNotContain((await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!.Items, t => t.Id == proposal.Id);
        Assert.Contains((await Send(new Backend.Application.Notifications.ListMyNotificationsQuery(w.Student))).Data!,
            n => n.Text.Contains("đã được chấp nhận") && n.Text.Contains("đã hủy"));
    }

    [Fact]
    public async Task AGroupWhoseProposalWasRejectedCanProposeAgainOrRegisterAnotherTopic()
    {
        var w = await OpenRound();
        var published = await Submit(w);
        await Publish(w);
        var input = new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorId = w.Lecturer, Title = "Đề xuất bị từ chối", Field = "CNPM", Description = "Mô tả"
        };
        var first = (await Send(new CreateProposalCommand(w.Student, input))).Response.Data!;
        await Send(new RejectProposalCommand(w.Lecturer, first.Id, null));

        var again = await Send(new CreateProposalCommand(w.Student, input));
        Assert.Equal(TopicResultStatus.Created, again.Status);
        await Send(new RejectProposalCommand(w.Lecturer, again.Response.Data!.Id, null));

        var registered = await Send(new RegisterTopicCommand(w.Student, published.Id, null));
        Assert.Equal(TopicResultStatus.Ok, registered.Status);
    }

    [Fact]
    public async Task EachRejectionNotifiesTheGroupAndTheProposalIsRejectedOnlyWhenNoLecturerIsLeft()
    {
        var w = await OpenRound();
        await Submit(w);
        await Publish(w);
        var proposal = (await Send(new CreateProposalCommand(w.Student, new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorIds = [w.Lecturer, w.OtherLecturer],
            Title = "Đề xuất bị từ chối", Field = "CNPM", Description = "Mô tả"
        }))).Response.Data!;

        var first = await Send(new RejectProposalCommand(w.Lecturer, proposal.Id, "Đã đủ nhóm."));
        Assert.Equal("Chờ GV duyệt", first.Response.Data!.Status);
        var second = await Send(new RejectProposalCommand(w.OtherLecturer, proposal.Id, null));
        Assert.Equal("Bị từ chối", second.Response.Data!.Status);

        var mine = (await Send(new ListMyProposalsQuery(w.Student, w.RoundId))).Response.Data!.Items.Single();
        Assert.All(mine.Invitations, i => Assert.Equal("Rejected", i.Status));
        Assert.Equal("Đã đủ nhóm.", mine.Invitations.Single(i => i.Lecturer.Id == w.Lecturer).Reason);
        var notices = (await Send(new Backend.Application.Notifications.ListMyNotificationsQuery(w.Student))).Data!
            .Where(n => n.Text.Contains("từ chối đề xuất")).ToList();
        Assert.Equal(2, notices.Count);
        Assert.Contains(notices, n => n.Text.Contains("Lý do: Đã đủ nhóm."));
        Assert.Contains(notices, n => n.Text.Contains("không còn giảng viên"));
    }

    [Fact]
    public async Task ImportSkipsRowsWithStudentCodesOutsideTheRoundAndSendsTheRest()
    {
        var w = await OpenRound();
        var import = new TopicImportDto
        {
            RoundId = w.RoundId,
            Rows =
            [
                new() { Row = 2, Title = "Đề tài nhập 1", Field = "CNPM", Description = "Mô tả", StudentCodes = [w.PartnerCode.ToLowerInvariant()] },
                new() { Row = 3, Title = "Đề tài MSSV sai", Field = "CNPM", Description = "Mô tả", StudentCodes = ["SV000000"] },
                new() { Row = 4, Title = "", Field = "CNPM", Description = "Mô tả" },
                new() { Row = 5, Title = "Đề tài nhập 2", Field = "AI", Description = "Mô tả" }
            ]
        };

        var preview = (await Send(new ImportTopicsCommand(w.Lecturer, import, DryRun: true))).Response.Data!;
        Assert.Equal(0, preview.Created);
        Assert.Empty((await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!.Items);
        Assert.Equal(w.Partner, Assert.Single(preview.Items[0].Students).Id);
        Assert.Contains("MSSV SV000000 không có trong danh sách sinh viên của đợt.", preview.Items[1].Errors);
        Assert.Contains("Nhập tên đề tài.", preview.Items[2].Errors);
        Assert.Empty(preview.Items[3].Errors);

        var done = (await Send(new ImportTopicsCommand(w.Lecturer, import, DryRun: false))).Response.Data!;
        Assert.Equal(2, done.Created);
        var mine = (await Send(new ListMyTopicsQuery(w.Lecturer, w.RoundId))).Response.Data!.Items;
        Assert.Equal(["Đề tài nhập 1", "Đề tài nhập 2"], mine.Select(t => t.Title).Order());
        Assert.Equal(w.Partner, Assert.Single(mine.Single(t => t.Title == "Đề tài nhập 1").Reservations!).StudentId);
        Assert.Equal(TopicResultStatus.Forbidden, (await Send(new ImportTopicsCommand(w.Outsider, import, DryRun: true))).Status);
    }

    private async Task SetStatus(Guid topicId, TopicStatus status)
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var topic = await db.ThesisTopics.SingleAsync(t => t.Id == topicId);
        topic.Status = status;
        await db.SaveChangesAsync();
    }

    private sealed class LoadComparer : IEqualityComparer<LecturerLoadDto>
    {
        public static readonly LoadComparer Instance = new();
        public bool Equals(LecturerLoadDto? a, LecturerLoadDto? b) =>
            a is not null && b is not null && a.LecturerId == b.LecturerId && a.Count == b.Count && a.Min == b.Min && a.Max == b.Max && a.Level == b.Level;
        public int GetHashCode(LecturerLoadDto obj) => obj.LecturerId.GetHashCode();
    }
}
