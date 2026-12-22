using Backend.Application;
using Backend.Application.Common.Storage;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Notifications;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// PDR-068, PDR-079 (P9a–c): giữ chỗ khi Giảng viên gửi đề tài kèm Sinh viên; quyền HTTP ở TopicApiTests.ReservationsOverHttp.
public sealed class TopicReservationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 9, 3, 3, 0, 0, TimeSpan.Zero));

    public TopicReservationTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        services.AddScoped<ICouncilRepository, CouncilRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddSingleton<IDocumentStorage>(new InMemoryAvatarStorage());
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private void Today(int month, int day) => _clock.Set(new DateTimeOffset(2026, month, day, 3, 0, 0, TimeSpan.Zero));

    // Đợt SeedWorld (gửi đề tài 01–06/09, đăng ký 11–16/09) chưa công bố; 5 sinh viên của đợt.
    private async Task<(ScoreWorkflowTests.World W, Guid[] S)> Setup()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var students = new Guid[5];
        for (var i = 0; i < students.Length; i++)
            students[i] = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Student, $"SVR{Guid.NewGuid():N}"[..12], $"Sinh viên {i}"));
        await Read(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).TopicsPublishedAt = null;
            db.RoundParticipants.AddRange(students.Select(id => new RoundParticipant { RoundId = w.RoundId, UserId = id, Kind = ParticipantKind.Student }));
            return await db.SaveChangesAsync();
        });
        return (w, students);
    }

    private Task<int> Publish(ScoreWorkflowTests.World w) => Read(async db =>
    {
        (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).TopicsPublishedAt = new DateTime(2026, 9, 7, 0, 0, 0, DateTimeKind.Utc);
        return await db.SaveChangesAsync();
    });

    private Task<TopicResult<TopicDto>> Create(ScoreWorkflowTests.World w, Guid lecturer, params Guid[] students) =>
        Send(new CreateTopicCommand(lecturer, new TopicInputDto
        {
            RoundId = w.RoundId, Title = $"Đề tài {Guid.NewGuid():N}"[..20], Field = "CNPM", Description = "Mô tả",
            ReservedStudentIds = [.. students]
        }));

    private Task<List<TopicReservation>> Reservations(Guid topicId) =>
        Read(db => db.TopicReservations.Where(r => r.TopicId == topicId).OrderBy(r => r.CreatedAt).ToListAsync());

    [Fact]
    public async Task LecturerInvitesStudentsWithChecksAndSeatCounts()
    {
        var (w, s) = await Setup();

        var created = await Create(w, w.A, s[0], s[1]);

        Assert.Equal(TopicResultStatus.Created, created.Status);
        var dto = created.Response.Data!;
        Assert.Equal(2, dto.ReservedCount);
        Assert.Equal(0, dto.OpenSeats);
        Assert.Equal(["Pending", "Pending"], dto.Reservations!.Select(r => r.Status));
        Assert.Equal(2, await Read(db => db.Notifications.CountAsync(n => n.Kind == NotificationKinds.Reservation)));
        Assert.All(await Read(db => db.Notifications.Where(n => n.Kind == NotificationKinds.Reservation).Select(n => n.Href).ToListAsync()),
            href => Assert.Equal($"/sv/dot/{w.RoundId}?tab=de-tai", href));
        Assert.Contains(await Read(db => db.TopicHistoryEntries.Where(h => h.TopicId == dto.Id).Select(h => h.Action).ToListAsync()),
            a => a == ReservationRules.Invite);

        Assert.Equal(TopicResultStatus.Invalid, (await Create(w, w.A, s[2], s[2])).Status);
        Assert.Equal(TopicResultStatus.Invalid, (await Create(w, w.A, s[2], s[3], s[4])).Status);
        Assert.Equal(TopicResultStatus.Invalid, (await Create(w, w.A, w.B)).Status);
        // Đang được giữ chỗ ở đề tài khác: được mời, kèm cảnh báo.
        var again = await Create(w, w.B, s[0]);
        Assert.Equal(TopicResultStatus.Created, again.Status);
        Assert.Single(again.Response.Data!.Warnings!);
        // Đã có nhóm: không mời được (số đề tài seed tránh trùng số đã cấp).
        w.Topics = 10;
        var grouped = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await Read(db =>
        {
            db.RoundParticipants.Add(new RoundParticipant { RoundId = w.RoundId, UserId = grouped.Students[0], Kind = ParticipantKind.Student });
            return db.SaveChangesAsync();
        });
        Assert.Equal(TopicResultStatus.Conflict, (await Create(w, w.A, grouped.Students[0])).Status);
        // Không có vai trò Hướng dẫn.
        await Read(async db =>
        {
            (await db.RoundParticipants.SingleAsync(p => p.RoundId == w.RoundId && p.UserId == w.C)).IsSupervisor = false;
            return await db.SaveChangesAsync();
        });
        Assert.Equal(TopicResultStatus.Forbidden, (await Create(w, w.C, s[3])).Status);

        // Sửa: bỏ s[1] (hủy lời mời), thêm s[2].
        var updated = await Send(new UpdateTopicCommand(w.A, dto.Id, new TopicInputDto
        {
            RoundId = w.RoundId, Title = dto.Title, Field = dto.Field, Description = dto.Description, ReservedStudentIds = [s[0], s[2]]
        }));
        Assert.Equal(TopicResultStatus.Ok, updated.Status);
        var rows = await Reservations(dto.Id);
        Assert.Equal(ReservationStatus.Cancelled, rows.Single(r => r.StudentId == s[1]).Status);
        Assert.Equal(ReservationStatus.Pending, rows.Single(r => r.StudentId == s[2]).Status);

        // Sau khi công bố thì không đổi được danh sách giữ chỗ.
        await Publish(w);
        var late = await Send(new UpdateTopicCommand(w.A, dto.Id, new TopicInputDto
        {
            RoundId = w.RoundId, Title = dto.Title, Field = dto.Field, Description = dto.Description, ReservedStudentIds = [s[0]]
        }));
        Assert.Equal(TopicResultStatus.Conflict, late.Status);
    }

    [Fact]
    public async Task StudentsConfirmIntoOneGroupAndNobodyElseJoinsByRegistering()
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A, s[0], s[1])).Response.Data!;
        var other = (await Create(w, w.B, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var mine = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!;
        var invite = mine.Single(r => r.TopicId == topic.Id);
        Assert.True(invite.CanRespond);

        var first = await Send(new ConfirmReservationCommand(s[0], invite.Id));
        Assert.Equal(TopicResultStatus.Ok, first.Status);
        var t = await Read(db => db.ThesisTopics.SingleAsync(x => x.Id == topic.Id));
        Assert.Equal(TopicStatus.Registered, t.Status);
        Assert.NotNull(t.GroupId);
        // Lời mời ở đề tài khác của cùng sinh viên bị thay thế; xác nhận lặp vẫn trả kết quả hiện tại.
        Assert.Equal(ReservationStatus.Superseded, (await Reservations(other.Id)).Single().Status);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.Equal(1, await Read(db => db.ThesisGroups.CountAsync(g => g.RoundId == w.RoundId && g.RepresentativeId == s[0])));

        // Người khác gọi lời mời này: như không tồn tại.
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new ConfirmReservationCommand(s[2], invite.Id))).Status);

        // s[1] từ chối: chỗ trả lại nhưng đề tài đã có nhóm nên không ai ghi danh vào thêm (PDR-068 G1 bỏ 2026-12-12).
        var second = (await Send(new ListMyReservationsQuery(s[1], w.RoundId))).Response.Data!.Single();
        Assert.Equal(TopicResultStatus.Ok, (await Send(new DeclineReservationCommand(s[1], second.Id))).Status);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new DeclineReservationCommand(s[1], second.Id))).Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[2], topic.Id, null))).Status);
        Assert.Equal(1, await Read(db => db.GroupMembers.CountAsync(m => m.GroupId == t.GroupId)));
    }

    // Bộ lọc loc=giu-cho của Giáo vụ đọc reservations từ danh sách đề tài của đợt; cảnh báo đếm sinh viên, không đếm lời mời.
    [Fact]
    public async Task StaffTopicListCarriesReservationsAndTheAlertCountsStudents()
    {
        var (w, s) = await Setup();
        var first = (await Create(w, w.A, s[0])).Response.Data!;
        var second = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 15);

        var items = (await Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!.Items;
        foreach (var id in new[] { first.Id, second.Id })
        {
            var reservation = Assert.Single(items.Single(i => i.Id == id).Reservations!);
            Assert.Equal((s[0], "Pending"), (reservation.StudentId, reservation.Status));
        }

        var overview = (await Send(new Backend.Application.Statistics.GetOverviewStatisticsQuery())).Response.Data!;
        var alert = Assert.Single(overview.Alerts, a => a.RoundId == w.RoundId
            && a.Kind == Backend.Application.Statistics.AttentionAlertKinds.ReservationExpiring);
        Assert.Equal(1, alert.Count);
    }

    [Fact]
    public async Task ReservedSeatsBlockOtherGroupsUntilTheyExpire()
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        // Đề tài còn lời mời hiệu lực thì tạm không nhận ghi danh của ai (nhóm 2 người hay 1 người).
        var codes = await Read(db => db.Users.Where(u => u.Id == s[2]).Select(u => u.UserCode).ToListAsync());
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[1], topic.Id, codes))).Status);
        var published = (await Send(new ListPublishedTopicsQuery(s[1], w.RoundId))).Response.Data!.Items.Single(i => i.Id == topic.Id);
        Assert.Equal(1, published.ReservedCount);
        Assert.Equal(1, published.OpenSeats);
        Assert.Empty(published.Group);
        var single = await Send(new RegisterTopicCommand(s[1], topic.Id, null));
        Assert.Equal(TopicResultStatus.Conflict, single.Status);
        Assert.Equal(TopicRules.TopicReservedMessage, single.Response.Message);

        // Cảnh báo Trang chủ trong 2 ngày trước hạn (16/09).
        Today(9, 15);
        var overview = (await Send(new Backend.Application.Statistics.GetOverviewStatisticsQuery())).Response.Data!;
        var alert = Assert.Single(overview.Alerts, a => a.RoundId == w.RoundId
            && a.Kind == Backend.Application.Statistics.AttentionAlertKinds.ReservationExpiring);
        Assert.Equal(1, alert.Count);
        Assert.Equal($"/giao-vu/dot/{w.RoundId}?tab=sinh-vien&loc=giu-cho", alert.Target);
        Assert.Matches(@"hạn \d{2}/\d{2}/\d{4}$", alert.Message);

        // Ngày 16/09 vẫn xác nhận được (đến 23:59); 17/09 thì hết hạn: xác nhận 409, job ghi Expired một lần.
        Today(9, 17);
        var invite = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single();
        Assert.Equal("Expired", invite.Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.Equal(1, await Send(new ExpireReservationsCommand()));
        Assert.Equal(0, await Send(new ExpireReservationsCommand()));
        Assert.Equal(ReservationStatus.Expired, (await Reservations(topic.Id)).Single().Status);
    }

    [Fact]
    public async Task ConfirmBeforePublicationOrOnTheLastDayBehaves()
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A, s[0])).Response.Data!;
        var id = (await Reservations(topic.Id)).Single().Id;
        // Chưa công bố: sinh viên chưa thấy lời mời.
        Assert.Empty((await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new ConfirmReservationCommand(s[0], id))).Status);
        await Publish(w);
        _clock.Set(new DateTimeOffset(2026, 9, 16, 23, 30, 0, TimeSpan.FromHours(7)));
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(s[0], id))).Status);
    }

    [Fact]
    public async Task DeletingATopicCancelsPendingInvitations()
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A, s[0])).Response.Data!;
        Assert.Equal(TopicResultStatus.Ok, (await Send(new DeleteTopicCommand(w.A, topic.Id))).Status);
        Assert.Empty(await Read(db => db.TopicReservations.ToListAsync()));
        Assert.Equal(2, await Read(db => db.Notifications.CountAsync(n => n.RecipientUserId == s[0] && n.Kind == NotificationKinds.Reservation)));
        Assert.All(await Read(db => db.Notifications.Where(n => n.RecipientUserId == s[0]).Select(n => n.Href).ToListAsync()),
            href => Assert.Equal($"/sv/dot/{w.RoundId}?tab=de-tai", href));
    }

    private Task<int> SetMax(ScoreWorkflowTests.World w, int max) => Read(async db =>
    {
        (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).MaxGroupSize = max;
        return await db.SaveChangesAsync();
    });

    private Task<string> CodeOf(Guid id) => Read(db => db.Users.Where(u => u.Id == id).Select(u => u.UserCode).SingleAsync());

    // B04/QA-09: yêu cầu thua tranh chấp đã lập kế hoạch theo số chỗ cũ; kho lưu kiểm lại sức chứa sau khi khóa đề tài
    // nên không để lại lời mời, lịch sử hay thông báo nào của yêu cầu thua.
    [Fact]
    public async Task StaleCapacityNeverLetsInvitationsExceedTheMaximum()
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A)).Response.Data!;
        var now = new DateTime(2026, 9, 3, 3, 0, 0, DateTimeKind.Utc);
        TopicReservation Invite(Guid student) => new() { TopicId = topic.Id, RoundId = w.RoundId, StudentId = student, CreatedById = w.A, CreatedAt = now };
        Notification Note(Guid student) => new()
        {
            BatchId = Guid.NewGuid(), RecipientUserId = student, SenderUserId = w.A, Kind = NotificationKinds.Reservation, Text = "Mời", CreatedAt = now
        };
        TopicHistoryEntry Note2() => new() { TopicId = topic.Id, ActorUserId = w.A, Category = TopicHistoryCategories.Group, Action = ReservationRules.Invite, CreatedAt = now };
        using var scope = _provider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<ITopicRepository>();

        Assert.True(await repo.SaveReservationChangesAsync(topic.Id, 2, false, [Invite(s[0]), Invite(s[1])], [], now, [Note2()], [Note(s[0]), Note(s[1])]));
        Assert.False(await repo.SaveReservationChangesAsync(topic.Id, 2, false, [Invite(s[2]), Invite(s[3])], [], now, [Note2()], [Note(s[2]), Note(s[3])]));

        var rows = await Reservations(topic.Id);
        Assert.Equal(new[] { s[0], s[1] }.Order(), rows.Select(r => r.StudentId).Order());
        Assert.Equal(1, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.TopicId == topic.Id && h.Action == ReservationRules.Invite)));
        Assert.Equal(2, await Read(db => db.Notifications.CountAsync(n => n.Kind == NotificationKinds.Reservation)));

        // Hủy một lời mời rồi mời người khác trong cùng yêu cầu vẫn đủ sức chứa; thêm nữa thì không.
        Assert.True(await repo.SaveReservationChangesAsync(topic.Id, 2, false, [Invite(s[2])], [rows[0].Id], now, [], []));
        Assert.False(await repo.SaveReservationChangesAsync(topic.Id, 2, false, [Invite(s[3])], [], now, [], []));
        Assert.Equal(3, (await Reservations(topic.Id)).Count);
        // Lời mời đã quá hạn không giữ chỗ.
        Assert.True(await repo.SaveReservationChangesAsync(topic.Id, 2, true, [Invite(s[4])], [], now, [], []));
    }

    // B05/QA-10: ghi danh thường ở đề tài khác trả chỗ của lời mời chờ, ghi lịch sử và báo giảng viên.
    [Fact]
    public async Task RegisteringElsewhereReleasesThePendingInvitation()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0])).Response.Data!;
        var y = (await Create(w, w.B)).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var invite = (await Reservations(x.Id)).Single();

        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[0], y.Id, null))).Status);

        Assert.Equal(ReservationStatus.Superseded, (await Reservations(x.Id)).Single().Status);
        var listed = (await Send(new ListPublishedTopicsQuery(s[1], w.RoundId))).Response.Data!.Items.Single(i => i.Id == x.Id);
        Assert.Equal((0, 2), (listed.ReservedCount, listed.OpenSeats));
        var entry = await Read(db => db.TopicHistoryEntries.SingleAsync(h => h.TopicId == x.Id && h.Action == "Giữ chỗ được thay thế"));
        Assert.Null(entry.ActorUserId);
        Assert.Equal(1, await Read(db => db.Notifications.CountAsync(n => n.RecipientUserId == w.A && n.Text.Contains("hết hiệu lực"))));
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.Equal(1, await Read(db => db.GroupMembers.CountAsync(m => m.StudentId == s[0])));
    }

    // B05: ghi danh thất bại (rollback) không được giải phóng nhầm lời mời của SV.
    [Fact]
    public async Task AFailedRegistrationDoesNotReleaseTheStudentsInvitation()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0])).Response.Data!;
        var y = (await Create(w, w.B)).Response.Data!;
        await Publish(w);
        Today(9, 12);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[1], y.Id, null))).Status);

        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[0], y.Id, null))).Status);

        Assert.Equal(ReservationStatus.Pending, (await Reservations(x.Id)).Single().Status);
        Assert.Equal(0, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.Action == "Giữ chỗ được thay thế")));
        Assert.Equal(0, await Read(db => db.GroupMembers.CountAsync(m => m.StudentId == s[0])));
    }

    // B06a/QA-13: Declined/Expired/Cancelled chỉ còn lịch sử, nhóm thường không thành nhóm mở.
    [Theory]
    [InlineData(ReservationStatus.Declined)]
    [InlineData(ReservationStatus.Expired)]
    [InlineData(ReservationStatus.Cancelled)]
    public async Task InvitationsThatAreOnlyHistoryDoNotOpenAnOrdinaryGroup(ReservationStatus ended)
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        await Read(async db =>
        {
            (await db.TopicReservations.SingleAsync(r => r.TopicId == topic.Id)).Status = ended;
            return await db.SaveChangesAsync();
        });

        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[1], topic.Id, null))).Status);
        var third = await Send(new RegisterTopicCommand(s[2], topic.Id, null));

        Assert.Equal((TopicResultStatus.Conflict, TopicRules.TopicTakenMessage), (third.Status, third.Response.Message));
        Assert.Equal(1, await Read(db => db.GroupMembers.CountAsync(m => m.GroupId == db.ThesisTopics.Single(t => t.Id == topic.Id).GroupId)));
    }

    // B06b/QA-14: xác nhận → hủy ghi danh → xác nhận lại không trả thành công giả; lịch sử xác nhận vẫn còn.
    [Fact]
    public async Task ConfirmAfterTheRegistrationWasCancelledIsRejected()
    {
        var (w, s) = await Setup();
        var topic = (await Create(w, w.A, s[0])).Response.Data!;
        var invite = (await Reservations(topic.Id)).Single();
        await Publish(w);
        Today(9, 12);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new CancelRegistrationCommand(s[0], topic.Id))).Status);

        var again = await Send(new ConfirmReservationCommand(s[0], invite.Id));

        Assert.Equal(TopicResultStatus.Conflict, again.Status);
        // QA-14: hủy ghi danh đóng hẳn lời mời (Cancelled), nên không còn chờ xác nhận.
        var stored = await Read(db => db.ThesisTopics.SingleAsync(t => t.Id == topic.Id));
        Assert.Equal((TopicStatus.NotRegistered, (Guid?)null), (stored.Status, stored.GroupId));
        Assert.Equal(ReservationStatus.Cancelled, (await Reservations(topic.Id)).Single().Status);
        Assert.Equal(1, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.TopicId == topic.Id && h.Action == ReservationRules.Confirm)));
        // Nhóm được giữ (PDR-047): sinh viên vẫn thuộc nhóm cũ và ghi danh lại bình thường.
        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[0], topic.Id, null))).Status);
    }

    // B03/B04 (PDR-069, PDR-084): số thành viên theo trần hiệu lực min(round.MaxGroupSize, 2), vượt thì chặn phía server và không tạo nhóm.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public async Task GroupSizeFollowsTheRoundMaximum(int max, int effective)
    {
        var (w, s) = await Setup();
        await SetMax(w, max);
        var topic = (await Create(w, w.A)).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var codes = new List<string>();
        foreach (var id in s) codes.Add(await CodeOf(id));

        var tooMany = await Send(new RegisterTopicCommand(s[0], topic.Id, codes.Skip(1).Take(effective).ToList()));
        Assert.Equal(TopicResultStatus.Invalid, tooMany.Status);
        Assert.Contains($"tối đa {effective} sinh viên", tooMany.Response.Message);
        Assert.Empty(await Read(db => db.ThesisGroups.ToListAsync()));

        // Trùng mã, mã của chính mình đều bị chặn khi chỉ còn chỗ cho người khác.
        if (effective > 1)
        {
            Assert.Equal(TopicResultStatus.Invalid, (await Send(new RegisterTopicCommand(s[0], topic.Id, [codes[0]]))).Status);
            Assert.Empty(await Read(db => db.ThesisGroups.ToListAsync()));
        }

        var ok = await Send(new RegisterTopicCommand(s[0], topic.Id, codes.Skip(1).Take(effective - 1).ToList()));
        Assert.Equal(TopicResultStatus.Ok, ok.Status);
        Assert.Equal(effective, await Read(db => db.GroupMembers.CountAsync()));
        // Đề xuất của sinh viên cũng dùng cùng số tối đa hiệu lực.
        var proposal = await Send(new CreateProposalCommand(s[4], new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorId = w.A, Title = "Đề xuất", Field = "CNPM", Description = "Mô tả",
            MemberCodes = [.. Enumerable.Range(0, effective).Select(i => $"KHONGCO{i}")]
        }));
        Assert.Equal(TopicResultStatus.Invalid, proposal.Status);
        Assert.Contains($"tối đa {effective} sinh viên", proposal.Response.Message);
    }

    // B08/PDR-064: hết hạn đăng ký ghi trạng thái thật vào CSDL bằng tác vụ, không cần ai truy cập; chạy lặp không ghi trùng.
    [Fact]
    public async Task ClosingRegistrationPersistsStatusesAndHistoryExactlyOnce()
    {
        var (w, s) = await Setup();
        var registered = (await Create(w, w.A)).Response.Data!;
        var empty = (await Create(w, w.A)).Response.Data!;
        await Publish(w);
        Today(9, 12);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[0], registered.Id, null))).Status);
        var proposal = (await Send(new CreateProposalCommand(s[3], new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorId = w.A, Title = "Đề xuất chờ", Field = "CNPM", Description = "Mô tả"
        }))).Response.Data!;

        // Hết ngày 16/09 (23:59 giờ Việt Nam) vẫn còn hạn.
        _clock.Set(new DateTimeOffset(2026, 9, 16, 23, 59, 0, TimeSpan.FromHours(7)));
        Assert.Equal(0, await Send(new CloseRegistrationsCommand()));

        _clock.Set(new DateTimeOffset(2026, 9, 17, 0, 0, 0, TimeSpan.FromHours(7)));
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new AcceptProposalCommand(w.A, proposal.Id))).Status);
        // B08: đọc danh sách sau hạn không tự chuyển trạng thái và không ghi audit mới; chỉ job mới làm.
        var historyBefore = await Read(db => db.TopicHistoryEntries.CountAsync());
        var statusesBefore = await Read(db => db.ThesisTopics.OrderBy(t => t.Id).Select(t => t.Status).ToListAsync());
        await Send(new ListRoundTopicsQuery(w.RoundId));
        await Send(new GetMyRegistrationQuery(s[0], w.RoundId));
        Assert.Equal(historyBefore, await Read(db => db.TopicHistoryEntries.CountAsync()));
        Assert.Equal(statusesBefore, await Read(db => db.ThesisTopics.OrderBy(t => t.Id).Select(t => t.Status).ToListAsync()));
        Assert.Equal(3, await Send(new CloseRegistrationsCommand()));
        Assert.Equal(0, await Send(new CloseRegistrationsCommand()));

        Task<TopicStatus> StatusOf(Guid id) => Read(db => db.ThesisTopics.Where(t => t.Id == id).Select(t => t.Status).SingleAsync());
        Assert.Equal(TopicStatus.InProgress, await StatusOf(registered.Id));
        Assert.Equal(TopicStatus.NoGroup, await StatusOf(empty.Id));
        Assert.Equal(TopicStatus.Cancelled, await StatusOf(proposal.Id));
        foreach (var id in new[] { registered.Id, empty.Id, proposal.Id })
        {
            var entry = await Read(db => db.TopicHistoryEntries.SingleAsync(h => h.TopicId == id && h.Detail!.Contains(CloseRegistrationsHandler.Reason)));
            Assert.Null(entry.ActorUserId);
        }
        // Nhóm và thành viên của đề xuất bị hủy được giữ (PDR-012).
        Assert.Equal(2, await Read(db => db.GroupMembers.CountAsync(m => m.StudentId == s[3] || m.StudentId == s[0])));
    }

    [Fact]
    public async Task StudentBoardShowsReservedStudents()
    {
        var (w, s) = await Setup();
        await Create(w, w.A, s[0]);
        var board = (await Send(new GetRoundStudentBoardQuery(w.RoundId, w.B, null, null, null))).Response.Data!;
        Assert.Equal(RoundStudentStates.Reserved, board.Items.Single(i => i.Id == s[0]).State);
        Assert.Equal(RoundStudentStates.NoGroup, board.Items.Single(i => i.Id == s[1]).State);
    }

    // QA-10: sinh viên tự lập nhóm/ghi danh/đề xuất ở nơi khác thì lời mời còn chờ không được giữ chỗ nữa.
    [Fact]
    public async Task RegisteringElsewhereSupersedesPendingInvitationsAndFreesSeats()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0], s[1])).Response.Data!;
        var y = (await Create(w, w.B, s[0])).Response.Data!;
        var z = (await Create(w, w.B)).Response.Data!;
        await Publish(w);
        Today(9, 12);

        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[0], z.Id, null))).Status);

        Assert.Equal(ReservationStatus.Superseded, (await Reservations(x.Id)).Single(r => r.StudentId == s[0]).Status);
        Assert.Equal(ReservationStatus.Superseded, (await Reservations(y.Id)).Single().Status);
        Assert.Equal(ReservationStatus.Pending, (await Reservations(x.Id)).Single(r => r.StudentId == s[1]).Status);
        // Chỗ của s[0] ở đề tài X được trả lại: chỉ còn một chỗ giữ cho s[1].
        var published = (await Send(new ListPublishedTopicsQuery(s[2], w.RoundId))).Response.Data!.Items.Single(i => i.Id == x.Id);
        Assert.Equal(1, published.ReservedCount);
        Assert.Equal(1, published.OpenSeats);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], (await Reservations(x.Id)).Single(r => r.StudentId == s[0]).Id))).Status);
    }

    // Đề tài còn lời mời hiệu lực thì tạm không nhận ghi danh của ai, kể cả người được mời (họ dùng xác nhận);
    // hết lời mời hiệu lực thì như đề tài thường.
    [Fact]
    public async Task ReservedTopicRejectsRegistrationUntilTheInvitationsAreGone()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);

        var byInvited = await Send(new RegisterTopicCommand(s[0], x.Id, null));
        Assert.Equal(TopicResultStatus.Conflict, byInvited.Status);
        Assert.Equal(TopicRules.TopicReservedMessage, byInvited.Response.Message);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[1], x.Id, null))).Status);
        Assert.Equal(0, await Read(db => db.GroupMembers.CountAsync(m => m.RoundId == w.RoundId)));
        // Sinh viên thấy đề tài đang giữ chỗ để giao diện khóa nút ghi danh (danh sách công bố và chi tiết).
        Assert.True((await Send(new GetTopicQuery(x.Id, s[1], ViewerRole.Student))).Response.Data!.Reserved);
        Assert.True((await Send(new ListPublishedTopicsQuery(s[1], w.RoundId))).Response.Data!.Items.Single(i => i.Id == x.Id).Reserved);

        var invite = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single();
        Assert.Equal(TopicResultStatus.Ok, (await Send(new DeclineReservationCommand(s[0], invite.Id))).Status);
        Assert.False((await Send(new GetTopicQuery(x.Id, s[1], ViewerRole.Student))).Response.Data!.Reserved);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[1], x.Id, null))).Status);
    }

    [Fact]
    public async Task ProposingATopicSupersedesPendingInvitationsOfTheGroupMembers()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0], s[1])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var codes = await Read(db => db.Users.Where(u => u.Id == s[1]).Select(u => u.UserCode).ToListAsync());

        var proposal = await Send(new CreateProposalCommand(s[0], new ProposalInputDto
        {
            RoundId = w.RoundId, Title = "Đề xuất của nhóm", Field = "CNPM", Description = "Mô tả", SupervisorId = w.B, MemberCodes = codes
        }));

        Assert.Equal(TopicResultStatus.Created, proposal.Status);
        Assert.All(await Reservations(x.Id), r => Assert.Equal(ReservationStatus.Superseded, r.Status));
        var published = (await Send(new ListPublishedTopicsQuery(s[2], w.RoundId))).Response.Data!.Items.Single(i => i.Id == x.Id);
        Assert.Equal(0, published.ReservedCount);
        Assert.Equal(2, published.OpenSeats);
    }

    // QA-14: hủy ghi danh thì lời mời đã xác nhận đóng hẳn, không xác nhận lại để "giữ chỗ" nữa.
    [Fact]
    public async Task CancellingRegistrationClosesTheConfirmedInvitationForGood()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var invite = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single();
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);

        Assert.Equal(TopicResultStatus.Ok, (await Send(new CancelRegistrationCommand(s[0], x.Id))).Status);

        Assert.Equal(ReservationStatus.Cancelled, (await Reservations(x.Id)).Single().Status);
        Assert.Equal(TopicStatus.NotRegistered, (await Read(db => db.ThesisTopics.SingleAsync(t => t.Id == x.Id))).Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new DeclineReservationCommand(s[0], invite.Id))).Status);
    }

    // Dữ liệu cũ: lời mời còn Confirmed dù nhóm đã hủy ghi danh vẫn không được báo "đã xác nhận".
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task LegacyConfirmedInvitationWithoutGroupDoesNotBlockRegistration(int registeringStudent)
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var invite = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single();
        await Read(async db =>
        {
            (await db.TopicReservations.SingleAsync(r => r.Id == invite.Id)).Status = ReservationStatus.Confirmed;
            return await db.SaveChangesAsync();
        });

        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.False((await Send(new GetTopicQuery(x.Id, s[1], ViewerRole.Student))).Response.Data!.Reserved);
        Assert.False((await Send(new ListPublishedTopicsQuery(s[1], w.RoundId))).Response.Data!.Items.Single(i => i.Id == x.Id).Reserved);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[registeringStudent], x.Id, null))).Status);
        Assert.Equal(ReservationStatus.Cancelled, (await Reservations(x.Id)).Single().Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
    }

    // S01: dữ liệu cũ Confirmed mà nhóm không còn thành viên được đọc là Cancelled ở mọi đường đọc; dữ liệu gốc giữ nguyên.
    [Fact]
    public async Task LegacyConfirmedInvitationWithoutGroupReadsAsCancelledEverywhere()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var invite = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single();
        await Read(async db =>
        {
            (await db.TopicReservations.SingleAsync(r => r.Id == invite.Id)).Status = ReservationStatus.Confirmed;
            return await db.SaveChangesAsync();
        });

        Assert.Equal("Cancelled", (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single().Status);
        var staff = (await Send(new ListRoundTopicsQuery(w.RoundId))).Response.Data!.Items.Single(i => i.Id == x.Id);
        Assert.Equal("Cancelled", staff.Reservations!.Single().Status);
        Assert.Equal(2, staff.OpenSeats);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new ConfirmReservationCommand(s[0], invite.Id))).Status);
        Assert.Equal(ReservationStatus.Confirmed, (await Reservations(x.Id)).Single().Status);
    }

    // QA-13: đề tài đã có nhóm thì không ai tự ghi danh vào thêm, kể cả đề tài từng có lời mời; người được mời dùng xác nhận.
    [Fact]
    public async Task NoOneJoinsAnExistingGroupByRegisteringAndInvitedStudentsConfirmInstead()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0], s[1])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        var first = (await Send(new ListMyReservationsQuery(s[0], w.RoundId))).Response.Data!.Single();
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(s[0], first.Id))).Status);

        // Người lạ và cả người đang được mời đều không vào nhóm bằng ghi danh.
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[2], x.Id, null))).Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[1], x.Id, null))).Status);
        Assert.Equal(1, await Read(db => db.GroupMembers.CountAsync(m => m.RoundId == w.RoundId)));

        // Người được mời vào nhóm bằng xác nhận lời mời.
        var second = (await Send(new ListMyReservationsQuery(s[1], w.RoundId))).Response.Data!.Single();
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(s[1], second.Id))).Status);
        Assert.Equal(2, await Read(db => db.GroupMembers.CountAsync(m => m.RoundId == w.RoundId)));
    }

    // Đề tài từng có lời mời nhưng đều bị từ chối vẫn là đề tài thường: nhóm đầu giữ, người sau bị chặn.
    [Fact]
    public async Task TopicWithOnlyDeclinedInvitationsBehavesLikeANormalTopic()
    {
        var (w, s) = await Setup();
        var x = (await Create(w, w.A, s[0], s[1])).Response.Data!;
        await Publish(w);
        Today(9, 12);
        foreach (var student in new[] { s[0], s[1] })
        {
            var invite = (await Send(new ListMyReservationsQuery(student, w.RoundId))).Response.Data!.Single();
            Assert.Equal(TopicResultStatus.Ok, (await Send(new DeclineReservationCommand(student, invite.Id))).Status);
        }

        Assert.Equal(TopicResultStatus.Ok, (await Send(new RegisterTopicCommand(s[2], x.Id, null))).Status);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new RegisterTopicCommand(s[3], x.Id, null))).Status);
        Assert.Equal(1, await Read(db => db.GroupMembers.CountAsync(m => m.RoundId == w.RoundId)));
    }
}
