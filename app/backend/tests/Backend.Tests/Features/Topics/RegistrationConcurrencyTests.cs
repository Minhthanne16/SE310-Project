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
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// Chỉ chạy khi có PostgreSQL thật: biến QLKLTN_TEST_POSTGRES là chuỗi kết nối tới một máy chủ
// dùng riêng cho test (ví dụ container tạm do scripts/test-ghi-danh.ps1 dựng). Không trỏ vào
// database dùng chung: mỗi lớp test tạo một database mới tên qlkltn_test_* rồi xóa.
public sealed class PostgresFactAttribute : FactAttribute
{
    public const string Variable = "QLKLTN_TEST_POSTGRES";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"Đặt {Variable} để chạy test đồng thời trên PostgreSQL.";
    }
}

// Cổng CI (D08): đã đòi PostgreSQL mà chưa cấu hình thì phải đỏ thay vì bỏ qua các test đồng thời.
public sealed class PostgresGateTests
{
    [Fact]
    public void PostgresIsConfiguredWhenTheRunRequiresIt()
    {
        if (Environment.GetEnvironmentVariable("QLKLTN_REQUIRE_POSTGRES") != "true") return;
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable)),
            $"QLKLTN_REQUIRE_POSTGRES=true nhưng thiếu {PostgresFactAttribute.Variable}.");
    }
}

// P03-S02/P03-S03 — verification "test tích hợp đồng thời" (PDR-012, PDR-047, PDR-054): nhiều request thật song song
// trên PostgreSQL, mỗi request một DbContext/kết nối riêng, áp dụng đúng migration của ứng dụng.
public sealed class RegistrationConcurrencyTests : IAsyncLifetime
{
    // Trong cửa sổ đăng ký của lịch mốc Dated(): "SV đăng ký" 2026-09-08..13.
    private static readonly DateTimeOffset DuringSubmission = new(2026, 9, 2, 3, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _clock = new(DuringSubmission);
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private string _testConnection = string.Empty;
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return;

        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        var testConnection = _testConnection = new NpgsqlConnectionStringBuilder(server) { Database = _database, MaxPoolSize = 50 }.ConnectionString;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(testConnection));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        _provider = services.BuildServiceProvider();

        // Migration thật của ứng dụng (tạo database rồi áp dụng), để kiểm đúng tên chỉ mục duy nhất.
        using var scope = _provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_provider is null) return;
        await _provider.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(_adminConnection);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    private ServiceProvider Provider => _provider!;

    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = Provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task<T> Query<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = Provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    // Mọi request chờ cùng một tín hiệu rồi chạy song song trên kết nối riêng.
    private static async Task<T[]> Race<T>(params Func<Task<T>>[] actions)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = actions.Select(async action => { await gate.Task; return await action(); }).ToArray();
        gate.SetResult();
        return await Task.WhenAll(tasks);
    }

    private sealed record Person(Guid Id, string Code);

    private sealed record World(Guid RoundId, Guid LecturerId, Person[] Students, Guid[] Topics);

    private async Task<Person> Seed(UserRole role, string code)
    {
        using var scope = Provider.CreateScope();
        var id = await RoundWorkflowTests.SeedUser(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            role, code, $"Người {code}", role == UserRole.Student ? "KTPM2023" : "CNPM");
        return new Person(id, code);
    }

    private async Task<World> PublishedRound(int students, int topics, int reservedFirst = 0, bool publish = true)
    {
        var s = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var lecturer = await Seed(UserRole.Lecturer, $"GV{s}");
        var people = new List<Person>();
        for (var i = 0; i < students; i++) people.Add(await Seed(UserRole.Student, $"SV{s}{i:D2}"));
        var round = (await Send(new CreateRoundCommand(new RoundInputDto { Name = $"Đợt {s}", Program = "Văn bằng 1", PeriodLabel = "K1" }))).Response.Data!;
        await Send(new UpdateRoundMilestonesCommand(round.Id, Dated()));
        await Send(new AddParticipantsCommand(round.Id, "lecturers", [lecturer.Code]));
        await Send(new AddParticipantsCommand(round.Id, "students", people.Select(x => x.Code).ToList()));
        Assert.Equal(RoundResultStatus.Ok, (await Send(new OpenRoundCommand(round.Id))).Status);
        var ids = new List<Guid>();
        for (var i = 1; i <= topics; i++)
            ids.Add((await Send(new CreateTopicCommand(lecturer.Id, new TopicInputDto
            {
                RoundId = round.Id, Title = $"Đề tài {i}", Field = "CNPM", Description = "Mô tả",
                ReservedStudentIds = i <= reservedFirst ? [people[i - 1].Id] : null
            }))).Response.Data!.Id);
        if (!publish) return new World(round.Id, lecturer.Id, people.ToArray(), ids.ToArray());
        _clock.Advance(TimeSpan.FromMinutes(1));
        _clock.PassSubmissionDeadline();
        Assert.Equal(RoundResultStatus.Ok, (await Send(new PublishRoundTopicsCommand(round.Id))).Status);
        _clock.Advance(TimeSpan.FromMinutes(1));
        return new World(round.Id, lecturer.Id, people.ToArray(), ids.ToArray());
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

    private Func<Task<TopicResult<MyRegistrationDto>>> Register(Person student, Guid topicId, params string[] members) =>
        () => Send(new RegisterTopicCommand(student.Id, topicId, members));

    private Func<Task<TopicResult<MyRegistrationDto>>> Cancel(Person student, Guid topicId) =>
        () => Send(new CancelRegistrationCommand(student.Id, topicId));

    private Func<Task<TopicResult<TopicDto>>> CreateProposal(Person student, Guid roundId, Guid lecturerId, string title) =>
        () => Send(new CreateProposalCommand(student.Id, new ProposalInputDto
        {
            RoundId = roundId,
            SupervisorId = lecturerId,
            Title = title,
            Field = "CNPM",
            Description = "Mô tả đề xuất"
        }));

    private Func<Task<TopicResult<TopicDto>>> AcceptProposal(Guid lecturerId, Guid proposalId) =>
        () => Send(new AcceptProposalCommand(lecturerId, proposalId));

    private Func<Task<TopicResult<TopicDto>>> CancelProposal(Person student, Guid proposalId) =>
        () => Send(new CancelProposalCommand(student.Id, proposalId));

    [PostgresFact]
    public async Task TwoDraftRoundsWithSameStudentCannotBothOpen()
    {
        var student = await Seed(UserRole.Student, $"SV{Guid.NewGuid():N}"[..10]);
        var rounds = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            var round = (await Send(new CreateRoundCommand(new RoundInputDto
            {
                Name = $"Đợt {Guid.NewGuid():N}", Program = "Văn bằng 1", PeriodLabel = "K1"
            }))).Response.Data!;
            await Send(new UpdateRoundMilestonesCommand(round.Id, Dated()));
            await Send(new AddParticipantsCommand(round.Id, "students", [student.Code]));
            rounds.Add(round.Id);
        }

        var results = await Race(rounds.Select(id => (Func<Task<RoundResult<RoundDto>>>)(() => Send(new OpenRoundCommand(id)))).ToArray());
        Assert.Single(results, r => r.Status == RoundResultStatus.Ok);
        Assert.Single(results, r => r.Status == RoundResultStatus.Conflict);
        Assert.Equal(1, await Query(db => db.ThesisRounds.CountAsync(r => rounds.Contains(r.Id) && r.Status == RoundStatus.Running)));
    }

    [PostgresFact]
    public async Task CancellingAndSubmittingOutlineCannotBothCommit()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        var student = w.Students[0];
        var group = (await Register(student, w.Topics[0])()).Response.Data!.Group!;

        async Task<OutlineWriteOutcome> Submit()
        {
            using var scope = Provider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IOutlineRepository>();
            var result = await repo.AddSubmissionAsync(new TopicSubmission
            {
                TopicId = w.Topics[0], Kind = SubmissionKind.Outline, ObjectKey = "race-outline",
                FileName = "outline.pdf", SubmittedById = student.Id, CreatedAt = DateTime.UtcNow
            }, group.Id, new TopicHistoryEntry
            {
                TopicId = w.Topics[0], ActorUserId = student.Id,
                Category = TopicHistoryCategories.Submission, Action = "Nộp đề cương"
            }, []);
            return result.Outcome;
        }

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelTask = Task.Run(async () => { await gate.Task; return await Cancel(student, w.Topics[0])(); });
        var submitTask = Task.Run(async () => { await gate.Task; return await Submit(); });
        gate.SetResult();
        var cancel = await cancelTask;
        var submitted = await submitTask;
        Assert.True((cancel.Status == TopicResultStatus.Ok) != (submitted == OutlineWriteOutcome.Done));
        Assert.Equal(submitted == OutlineWriteOutcome.Done,
            await Query(db => db.TopicSubmissions.AnyAsync(s => s.TopicId == w.Topics[0] && s.Kind == SubmissionKind.Outline)));
    }

    [PostgresFact]
    public async Task OpeningDraftRoundAndAddingItsStudentToRunningRoundCannotBothSucceed()
    {
        var student = await Seed(UserRole.Student, $"SV{Guid.NewGuid():N}"[..10]);
        var running = (await Send(new CreateRoundCommand(new RoundInputDto
            { Name = $"Đợt {Guid.NewGuid():N}", Program = "Văn bằng 1", PeriodLabel = "K1" }))).Response.Data!;
        var draft = (await Send(new CreateRoundCommand(new RoundInputDto
            { Name = $"Đợt {Guid.NewGuid():N}", Program = "Văn bằng 1", PeriodLabel = "K2" }))).Response.Data!;
        foreach (var id in new[] { running.Id, draft.Id })
            await Send(new UpdateRoundMilestonesCommand(id, Dated()));
        await Send(new AddParticipantsCommand(draft.Id, "students", [student.Code]));
        await Send(new OpenRoundCommand(running.Id));

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var openTask = Task.Run(async () => { await gate.Task; return await Send(new OpenRoundCommand(draft.Id)); });
        var addTask = Task.Run(async () => { await gate.Task; return await Send(new AddParticipantsCommand(running.Id, "students", [student.Code])); });
        gate.SetResult();
        var opened = await openTask;
        var added = await addTask;
        Assert.True((opened.Status == RoundResultStatus.Ok) != (added.Response.Data!.Added == 1));
        Assert.Equal(1, await Query(db => db.RoundParticipants.CountAsync(p => p.UserId == student.Id && p.Round!.Status == RoundStatus.Running)));
    }

    // Bất biến của PDR-054 sau mọi cuộc đua: một đề tài tối đa một nhóm và một lần ghi danh đang hiệu lực,
    // một sinh viên tối đa một nhóm trong đợt, một nhóm tối đa một đề tài.
    private async Task AssertInvariants(Guid roundId)
    {
        var activePerTopic = await Query(db => db.TopicRegistrations.Where(r => r.CancelledAt == null)
            .GroupBy(r => r.TopicId).Select(g => g.Count()).ToListAsync());
        Assert.All(activePerTopic, c => Assert.Equal(1, c));
        var groupsPerStudent = await Query(db => db.GroupMembers.Where(m => m.RoundId == roundId)
            .GroupBy(m => m.StudentId).Select(g => g.Count()).ToListAsync());
        Assert.All(groupsPerStudent, c => Assert.Equal(1, c));
        var topicsPerGroup = await Query(db => db.ThesisTopics.Where(t => t.GroupId != null)
            .GroupBy(t => t.GroupId).Select(g => g.Count()).ToListAsync());
        Assert.All(topicsPerGroup, c => Assert.Equal(1, c));
        // Đề tài có nhóm thì đúng là Đã đăng ký và khớp lần ghi danh đang hiệu lực.
        var mismatched = await Query(db => db.ThesisTopics.CountAsync(t =>
            (t.GroupId != null) != (t.Status == TopicStatus.Registered) ||
            (t.GroupId != null && !db.TopicRegistrations.Any(r => r.TopicId == t.Id && r.GroupId == t.GroupId && r.CancelledAt == null))));
        Assert.Equal(0, mismatched);
    }

    [PostgresFact]
    public async Task OfManyGroupsRacingForOneTopicExactlyOneWinsAndLosersSaveNothing()
    {
        var w = await PublishedRound(students: 8, topics: 1);

        var results = await Race(w.Students.Select(s => Register(s, w.Topics[0])).ToArray());

        Assert.Single(results, r => r.Status == TopicResultStatus.Ok);
        var losers = results.Where(r => r.Status != TopicResultStatus.Ok).ToList();
        Assert.Equal(7, losers.Count);
        Assert.All(losers, r =>
        {
            Assert.Equal(TopicResultStatus.Conflict, r.Status);
            Assert.Equal(TopicRules.TopicTakenMessage, r.Response.Message);
        });
        Assert.Equal(1, await Query(db => db.ThesisGroups.CountAsync(g => g.RoundId == w.RoundId)));
        Assert.Equal(1, await Query(db => db.TopicRegistrations.CountAsync()));
        Assert.Equal(1, await Query(db => db.TopicHistoryEntries.CountAsync(h => h.TopicId == w.Topics[0] && h.Action == "Ghi danh")));
        await AssertInvariants(w.RoundId);

        // Nhóm thua làm mới danh sách thì thấy đề tài đã có nhóm và vẫn ghi danh được đề tài khác.
        var loserIndex = Array.FindIndex(results, r => r.Status != TopicResultStatus.Ok);
        var loserView = (await Send(new GetMyRegistrationQuery(w.Students[loserIndex].Id, w.RoundId))).Response.Data!;
        Assert.Null(loserView.Group);
        Assert.True(loserView.RegistrationOpen);
    }

    [PostgresFact]
    public async Task TwoRepresentativesPullingTheSameStudentLeaveThatStudentInExactlyOneGroup()
    {
        var w = await PublishedRound(students: 3, topics: 2);
        var (a, b, shared) = (w.Students[0], w.Students[1], w.Students[2]);

        var results = await Race(Register(a, w.Topics[0], shared.Code), Register(b, w.Topics[1], shared.Code));

        var winner = Assert.Single(results, r => r.Status == TopicResultStatus.Ok);
        var loser = Assert.Single(results, r => r.Status != TopicResultStatus.Ok);
        Assert.Contains(loser.Status, new[] { TopicResultStatus.Conflict, TopicResultStatus.Invalid });
        Assert.Equal(1, await Query(db => db.GroupMembers.CountAsync(m => m.StudentId == shared.Id)));
        Assert.Equal(1, await Query(db => db.ThesisTopics.CountAsync(t => t.GroupId != null)));
        await AssertInvariants(w.RoundId);

        // Sau tải lại, đại diện và thành viên của nhóm thắng không đổi.
        var reloaded = (await Send(new GetMyRegistrationQuery(shared.Id, w.RoundId))).Response.Data!;
        Assert.Equal(winner.Response.Data!.Group!.Id, reloaded.Group!.Id);
        Assert.Equal(winner.Response.Data.Group.RepresentativeId, reloaded.Group.RepresentativeId);
        Assert.Equal(2, reloaded.Group.Members.Count);
    }

    [PostgresFact]
    public async Task ADoubleSubmitForTwoTopicsCreatesOneGroupHoldingOneTopic()
    {
        var w = await PublishedRound(students: 2, topics: 2);
        var (rep, partner) = (w.Students[0], w.Students[1]);

        var results = await Race(Register(rep, w.Topics[0], partner.Code), Register(rep, w.Topics[1], partner.Code));

        Assert.Single(results, r => r.Status == TopicResultStatus.Ok);
        Assert.Single(results, r => r.Status == TopicResultStatus.Conflict);
        Assert.Equal(1, await Query(db => db.ThesisGroups.CountAsync(g => g.RoundId == w.RoundId)));
        Assert.Equal(1, await Query(db => db.TopicRegistrations.CountAsync()));
        await AssertInvariants(w.RoundId);
    }

    [PostgresFact]
    public async Task RepresentativeCancellingSeveralTimesAtOnceTakesEffectOnce()
    {
        var w = await PublishedRound(students: 2, topics: 1);
        var (rep, partner) = (w.Students[0], w.Students[1]);
        var group = (await Register(rep, w.Topics[0], partner.Code)()).Response.Data!.Group!;
        _clock.Advance(TimeSpan.FromMinutes(1));

        // PDR-047 (sửa 2026-12-12): chỉ đại diện được hủy; thành viên thường bị chặn và không đổi gì.
        var denied = await Cancel(partner, w.Topics[0])();
        Assert.Equal(TopicResultStatus.Forbidden, denied.Status);
        Assert.Equal(TopicRules.OnlyRepresentativeCancelMessage, denied.Response.Message);

        var results = await Race(Cancel(rep, w.Topics[0]), Cancel(rep, w.Topics[0]), Cancel(rep, w.Topics[0]));

        Assert.Single(results, r => r.Status == TopicResultStatus.Ok);
        Assert.All(results.Where(r => r.Status != TopicResultStatus.Ok), r =>
        {
            Assert.Equal(TopicResultStatus.Conflict, r.Status);
            Assert.Equal(TopicRules.NotRegisteredMessage, r.Response.Message);
        });
        Assert.Equal(1, await Query(db => db.TopicHistoryEntries.CountAsync(h => h.TopicId == w.Topics[0] && h.Action == "Hủy ghi danh")));
        var registration = await Query(db => db.TopicRegistrations.SingleAsync());
        Assert.NotNull(registration.CancelledAt);
        var topic = await Query(db => db.ThesisTopics.AsNoTracking().SingleAsync(t => t.Id == w.Topics[0]));
        Assert.Null(topic.GroupId);
        Assert.Equal(TopicStatus.NotRegistered, topic.Status);

        // Nhóm giữ nguyên thành viên/đại diện; cả hai thành viên tra cứu được lần ghi danh cũ.
        foreach (var member in new[] { rep, partner })
        {
            var view = (await Send(new GetMyRegistrationQuery(member.Id, w.RoundId))).Response.Data!;
            Assert.Equal(group.Id, view.Group!.Id);
            Assert.Equal(rep.Id, view.Group.RepresentativeId);
            Assert.Equal(2, view.Group.Members.Count);
            Assert.Null(view.Topic);
            Assert.NotNull(Assert.Single(view.History).CancelledAt);
        }
        await AssertInvariants(w.RoundId);
    }

    [PostgresFact]
    public async Task CancellingWhileAnotherGroupRegistersNeverGivesTheTopicTwoGroups()
    {
        var w = await PublishedRound(students: 3, topics: 1);
        var (rep, partner, other) = (w.Students[0], w.Students[1], w.Students[2]);
        await Register(rep, w.Topics[0], partner.Code)();
        _clock.Advance(TimeSpan.FromMinutes(1));

        var results = await Race(Cancel(rep, w.Topics[0]), Register(other, w.Topics[0]));

        Assert.Equal(TopicResultStatus.Ok, results[0].Status);
        // Ghi danh của nhóm khác thắng hoặc thua tùy thứ tự, nhưng bất biến luôn giữ.
        Assert.Contains(results[1].Status, new[] { TopicResultStatus.Ok, TopicResultStatus.Conflict });
        await AssertInvariants(w.RoundId);
    }

    // B04/QA-09: hai yêu cầu cùng đọc sức chứa cũ, mỗi bên mời hai SV khác nhau; chỉ một bên được thắng.
    // Giữ khóa dòng đề tài bằng một kết nối riêng để một request phải chờ khóa; trả về hàm nhả khóa.
    private Task<Func<Task>> HoldTopicLock(Guid topicId) => HoldRowLock("ThesisTopics", topicId);

    private async Task<Func<Task>> HoldRowLock(string table, Guid id)
    {
        var connection = new NpgsqlConnection(_testConnection);
        await connection.OpenAsync();
        var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand($"SELECT 1 FROM \"{table}\" WHERE \"Id\" = '{id}' FOR UPDATE", connection, transaction))
            await command.ExecuteNonQueryAsync();
        return async () =>
        {
            await transaction.CommitAsync();
            await connection.DisposeAsync();
        };
    }

    // Chờ đến khi có một phiên khác đang bị chặn bởi khóa (request đã đọc hạn rồi dừng ở khóa).
    private async Task WaitUntilSomeoneWaitsOnALock(int sessions = 1)
    {
        for (var i = 0; i < 100; i++)
        {
            var waiting = await Query(async db => (await db.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'").ToListAsync()).Single());
            if (waiting >= sessions) return;
            await Task.Delay(50);
        }
        Assert.Fail("Không có request nào đang chờ khóa.");
    }

    private Task PassRegistrationEnd(Guid roundId) => PassMilestoneEnd(roundId, MilestoneKey.TopicRegistration);

    private async Task PassMilestoneEnd(Guid roundId, MilestoneKey key)
    {
        var end = await Query(db => db.RoundMilestones.Where(m => m.RoundId == roundId && m.Key == key)
            .Select(m => m.EndDate).SingleAsync());
        _clock.Set(new DateTimeOffset(end!.Value.AddDays(1).ToDateTime(new TimeOnly(0, 30)), TimeSpan.FromHours(7)));
    }

    [PostgresFact]
    public async Task AProposalWaitingOnAnInvitationRollsBackAfterTheDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1, reservedFirst: 1);
        var inviteId = await Query(db => db.TopicReservations.Select(r => r.Id).SingleAsync());
        var release = await HoldRowLock("TopicReservations", inviteId);
        var pending = Send(new CreateProposalCommand(w.Students[0].Id, new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorId = w.LecturerId, Title = "Proposal", Field = "CNPM", Description = "Description"
        }));

        try
        {
            await WaitUntilSomeoneWaitsOnALock();
            await PassRegistrationEnd(w.RoundId);
        }
        finally
        {
            await release();
        }

        var result = await pending;
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage), (result.Status, result.Response.Message));
        Assert.False(await Query(db => db.ThesisGroups.AnyAsync()));
        Assert.False(await Query(db => db.ThesisTopics.AnyAsync(t => t.Source == TopicSource.StudentProposal)));
        Assert.Equal(ReservationStatus.Pending, await Query(db => db.TopicReservations.Select(r => r.Status).SingleAsync()));
        Assert.False(await Query(db => db.TopicHistoryEntries.AnyAsync(h => h.Action == "Giữ chỗ được thay thế")));
    }

    [PostgresFact]
    public async Task ClosingRegistrationRechecksTheDeadlineAfterAnExtensionCommits()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        await PassRegistrationEnd(w.RoundId);
        using var scope = Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisRounds\" WHERE \"Id\" = {w.RoundId} FOR UPDATE");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisTopics\" WHERE \"Id\" = {w.Topics[0]} FOR UPDATE");
        var pending = Send(new CloseRegistrationsCommand());

        await WaitUntilSomeoneWaitsOnALock();
        var today = RoundRules.TodayVietnam(_clock);
        await db.RoundMilestones.Where(m => m.RoundId == w.RoundId && m.Key == MilestoneKey.TopicRegistration)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.EndDate, today));
        await transaction.CommitAsync();

        Assert.Equal(0, await pending);
        Assert.Equal(TopicStatus.NotRegistered, await Query(ctx => ctx.ThesisTopics.Select(t => t.Status).SingleAsync()));
        Assert.False(await Query(ctx => ctx.TopicHistoryEntries.AnyAsync(h => h.Action == "Hết hạn đăng ký")));
    }

    [PostgresFact]
    public async Task ExpiringAnInvitationRechecksTheDeadlineAfterAnExtensionCommits()
    {
        var w = await PublishedRound(students: 1, topics: 1, reservedFirst: 1);
        await PassRegistrationEnd(w.RoundId);
        using var scope = Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisRounds\" WHERE \"Id\" = {w.RoundId} FOR UPDATE");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"TopicReservations\" WHERE \"TopicId\" = {w.Topics[0]} FOR UPDATE");
        var pending = Send(new ExpireReservationsCommand());

        await WaitUntilSomeoneWaitsOnALock();
        var today = RoundRules.TodayVietnam(_clock);
        await db.RoundMilestones.Where(m => m.RoundId == w.RoundId && m.Key == MilestoneKey.TopicRegistration)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.EndDate, today));
        await transaction.CommitAsync();

        Assert.Equal(0, await pending);
        Assert.Equal(ReservationStatus.Pending, await Query(ctx => ctx.TopicReservations.Select(r => r.Status).SingleAsync()));
        Assert.False(await Query(ctx => ctx.TopicHistoryEntries.AnyAsync(h => h.Action == ReservationRules.Expire)));
    }

    [PostgresFact]
    public async Task EditingAProposalWaitingOnTheLockDoesNotSaveAfterTheDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        var proposal = (await Send(new CreateProposalCommand(w.Students[0].Id, new ProposalInputDto
        {
            RoundId = w.RoundId, SupervisorId = w.LecturerId, Title = "Original", Field = "CNPM", Description = "Description"
        }))).Response.Data!;
        var release = await HoldTopicLock(proposal.Id);
        var pending = Send(new UpdateProposalCommand(w.Students[0].Id, proposal.Id, new ProposalUpdateDto
        {
            SupervisorId = w.LecturerId, Title = "Changed", Field = "CNPM", Description = "Description"
        }));

        try
        {
            await WaitUntilSomeoneWaitsOnALock();
            await PassRegistrationEnd(w.RoundId);
        }
        finally
        {
            await release();
        }

        var result = await pending;
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage), (result.Status, result.Response.Message));
        Assert.Equal("Original", await Query(db => db.ThesisTopics.Where(t => t.Id == proposal.Id).Select(t => t.Title).SingleAsync()));
    }

    [PostgresFact]
    public async Task DecliningAnInvitationWaitingOnTheLockDoesNotSaveAfterTheDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1, reservedFirst: 1);
        var inviteId = await Query(db => db.TopicReservations.Select(r => r.Id).SingleAsync());
        var release = await HoldRowLock("TopicReservations", inviteId);
        var pending = Send(new DeclineReservationCommand(w.Students[0].Id, inviteId));

        try
        {
            await WaitUntilSomeoneWaitsOnALock();
            await PassRegistrationEnd(w.RoundId);
        }
        finally
        {
            await release();
        }

        Assert.Equal(TopicResultStatus.Conflict, (await pending).Status);
        Assert.Equal(ReservationStatus.Pending, await Query(db => db.TopicReservations.Select(r => r.Status).SingleAsync()));
    }

    [PostgresFact]
    public async Task ACancellationWaitingOnTheLockNeverCommitsAfterTheDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        await Register(w.Students[0], w.Topics[0])();
        var release = await HoldTopicLock(w.Topics[0]);
        var pending = Cancel(w.Students[0], w.Topics[0])();
        await WaitUntilSomeoneWaitsOnALock();
        await PassRegistrationEnd(w.RoundId);
        await release();

        var result = await pending;
        Assert.Equal(TopicResultStatus.Conflict, result.Status);
        Assert.Equal(TopicRules.RegistrationClosedMessage, result.Response.Message);
        Assert.Null((await Query(db => db.TopicRegistrations.SingleAsync())).CancelledAt);
    }

    [PostgresFact]
    public async Task APublicationWaitingOnTheLockNeverCommitsAfterTheRegistrationDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1, publish: false);
        _clock.PassSubmissionDeadline();
        var release = await HoldRowLock("ThesisRounds", w.RoundId);
        var pending = Send(new PublishRoundTopicsCommand(w.RoundId));
        await WaitUntilSomeoneWaitsOnALock();
        await PassRegistrationEnd(w.RoundId);
        await release();

        Assert.Equal(RoundResultStatus.Conflict, (await pending).Status);
        Assert.Null(await Query(db => db.ThesisRounds.Where(r => r.Id == w.RoundId).Select(r => r.TopicsPublishedAt).SingleAsync()));
    }

    [PostgresFact]
    public async Task TheSameInvitationSavedTwiceAtOnceIsStoredOnce()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        Func<Task<bool>> invite = async () =>
        {
            using var scope = Provider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<ITopicRepository>();
            var row = new TopicReservation { TopicId = w.Topics[0], RoundId = w.RoundId, StudentId = w.Students[0].Id, CreatedById = w.LecturerId, CreatedAt = DateTime.UtcNow };
            return await repo.SaveReservationChangesAsync(w.Topics[0], 2, false, [row], [], DateTime.UtcNow, [], []);
        };
        Assert.Single(await Race(invite, invite), r => r);
        Assert.Equal(1, await Query(db => db.TopicReservations.CountAsync()));
    }

    // B02/B08: request ghi danh đọc hạn lúc còn mở rồi chờ khóa; khi có khóa thì hạn đã hết → không tạo nhóm/ghi danh.
    [PostgresFact]
    public async Task ARegistrationWaitingOnTheLockNeverCommitsAfterTheDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        var release = await HoldTopicLock(w.Topics[0]);
        var pending = Send(new RegisterTopicCommand(w.Students[0].Id, w.Topics[0], []));
        await WaitUntilSomeoneWaitsOnALock();
        await PassRegistrationEnd(w.RoundId);
        await release();
        var result = await pending;
        Assert.Equal(TopicResultStatus.Conflict, result.Status);
        Assert.Equal(TopicRules.RegistrationClosedMessage, result.Response.Message);
        Assert.Equal(0, await Query(db => db.ThesisGroups.CountAsync(g => g.RoundId == w.RoundId)));
        Assert.Equal(0, await Query(db => db.TopicRegistrations.CountAsync()));
        await AssertInvariants(w.RoundId);
    }

    // S02: hạn đăng ký bị sửa (rút về hôm qua) ở giao dịch khác trong lúc request chờ khóa đề tài; sau khi có khóa,
    // request phải dùng hạn đang có hiệu lực, không dùng hạn đã đọc trước khi chờ.
    private async Task ShortenRegistrationEnd(Guid roundId)
    {
        var yesterday = RoundRules.TodayVietnam(_clock).AddDays(-1);
        await Query(db => db.RoundMilestones.Where(m => m.RoundId == roundId && m.Key == MilestoneKey.TopicRegistration)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.EndDate, yesterday)));
    }

    [PostgresFact]
    public async Task ARegistrationWaitingOnTheLockUsesTheDeadlineThatIsCurrentAfterTheWait()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        var release = await HoldTopicLock(w.Topics[0]);
        var pending = Send(new RegisterTopicCommand(w.Students[0].Id, w.Topics[0], []));
        await WaitUntilSomeoneWaitsOnALock();
        await ShortenRegistrationEnd(w.RoundId);
        await release();

        var result = await pending;
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage), (result.Status, result.Response.Message));
        Assert.Equal(0, await Query(db => db.ThesisGroups.CountAsync(g => g.RoundId == w.RoundId)));
        Assert.Equal(0, await Query(db => db.TopicRegistrations.CountAsync()));
    }

    [PostgresFact]
    public async Task ACancellationWaitingOnTheLockUsesTheDeadlineThatIsCurrentAfterTheWait()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        Assert.Equal(TopicResultStatus.Ok, (await Register(w.Students[0], w.Topics[0])()).Status);
        var release = await HoldTopicLock(w.Topics[0]);
        var pending = Send(new CancelRegistrationCommand(w.Students[0].Id, w.Topics[0]));
        await WaitUntilSomeoneWaitsOnALock();
        await ShortenRegistrationEnd(w.RoundId);
        await release();

        var result = await pending;
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage), (result.Status, result.Response.Message));
        Assert.Equal(TopicStatus.Registered, await Query(db => db.ThesisTopics.Select(t => t.Status).SingleAsync()));
        Assert.Equal(1, await Query(db => db.ThesisGroups.CountAsync(g => g.RoundId == w.RoundId)));
        Assert.False(await Query(db => db.TopicHistoryEntries.AnyAsync(h => h.Action == TopicHistoryActions.RegistrationCancelled)));
    }

    [PostgresFact]
    public async Task AReservationConfirmWaitingOnTheLockUsesTheDeadlineThatIsCurrentAfterTheWait()
    {
        var w = await PublishedRound(students: 1, topics: 1, reservedFirst: 1);
        var inviteId = await Query(db => db.TopicReservations.Select(r => r.Id).SingleAsync());
        var release = await HoldTopicLock(w.Topics[0]);
        var pending = Send(new ConfirmReservationCommand(w.Students[0].Id, inviteId));
        await WaitUntilSomeoneWaitsOnALock();
        await ShortenRegistrationEnd(w.RoundId);
        await release();

        var result = await pending;
        Assert.Equal((TopicResultStatus.Conflict, TopicRules.RegistrationClosedMessage), (result.Status, result.Response.Message));
        Assert.Equal(ReservationStatus.Pending, await Query(db => db.TopicReservations.Select(r => r.Status).SingleAsync()));
        Assert.Equal(0, await Query(db => db.GroupMembers.CountAsync()));
        Assert.False(await Query(db => db.TopicHistoryEntries.AnyAsync(h => h.Action == ReservationRules.Confirm)));
    }

    // B02: duyệt đề xuất đang chờ khóa không thành công sau hạn đăng ký.
    [PostgresFact]
    public async Task AnAcceptWaitingOnTheLockNeverCommitsAfterTheDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1);
        var proposal = (await CreateProposal(w.Students[0], w.RoundId, w.LecturerId, "Đề xuất")()).Response.Data!;
        var release = await HoldTopicLock(proposal.Id);
        var pending = Send(new AcceptProposalCommand(w.LecturerId, proposal.Id));
        await WaitUntilSomeoneWaitsOnALock();
        await PassRegistrationEnd(w.RoundId);
        await release();
        Assert.Equal(TopicResultStatus.Conflict, (await pending).Status);
        Assert.Equal(TopicStatus.PendingApproval, await Query(db => db.ThesisTopics.Where(t => t.Id == proposal.Id).Select(t => t.Status).SingleAsync()));
        Assert.Equal(0, await Query(db => db.TopicRegistrations.CountAsync()));
    }

    private static TopicInputDto Edit(Guid roundId, string title, params Guid[] invited) => new()
    {
        RoundId = roundId, Title = title, Field = "CNPM", Description = "Mô tả", ReservedStudentIds = [.. invited]
    };

    // Sửa cả nội dung lẫn lời mời: request thua vì hết chỗ trả 409 thì tên đề tài và lịch sử sửa cũng không được lưu.
    [PostgresFact]
    public async Task AnEditLosingTheSeatRaceLeavesNoContentOrHistoryBehind()
    {
        var w = await PublishedRound(students: 4, topics: 1, publish: false);
        var (topicId, s) = (w.Topics[0], w.Students);
        var release = await HoldRowLock("ThesisTopics", topicId);
        var first = Send(new UpdateTopicCommand(w.LecturerId, topicId, Edit(w.RoundId, "Tên A", s[0].Id, s[1].Id)));
        var second = Send(new UpdateTopicCommand(w.LecturerId, topicId, Edit(w.RoundId, "Tên B", s[2].Id, s[3].Id)));
        await WaitUntilSomeoneWaitsOnALock(2); // cả hai đã đọc sức chứa còn trống
        await release();
        var results = await Task.WhenAll(first, second);

        var winner = Assert.Single(results, r => r.Status == TopicResultStatus.Ok).Response.Data!;
        Assert.Single(results, r => r.Status == TopicResultStatus.Conflict);
        Assert.Equal(winner.Title, await Query(db => db.ThesisTopics.Where(t => t.Id == topicId).Select(t => t.Title).SingleAsync()));
        Assert.Equal(1, await Query(db => db.TopicHistoryEntries.CountAsync(h => h.TopicId == topicId && h.Action == "Sửa đề tài")));
        Assert.Equal(2, await Query(db => db.TopicReservations.CountAsync(r => r.TopicId == topicId)));
    }

    // PDR-048: request đọc hạn lúc còn mở rồi chờ khóa đợt qua hạn GV gửi thì không thêm/sửa/xóa được.
    [PostgresFact]
    public async Task TopicWritesWaitingOnTheRoundLockNeverCommitAfterTheSubmissionDeadline()
    {
        var w = await PublishedRound(students: 1, topics: 1, publish: false);
        var topicId = w.Topics[0];
        var release = await HoldRowLock("ThesisRounds", w.RoundId);
        var create = Send(new CreateTopicCommand(w.LecturerId, Edit(w.RoundId, "Đề tài muộn")));
        var update = Send(new UpdateTopicCommand(w.LecturerId, topicId, Edit(w.RoundId, "Tên muộn", w.Students[0].Id)));
        var delete = Send(new DeleteTopicCommand(w.LecturerId, topicId));
        await WaitUntilSomeoneWaitsOnALock(3);
        await PassMilestoneEnd(w.RoundId, MilestoneKey.TopicSubmission);
        await release();

        foreach (var (status, message) in new[]
                 {
                     ((await create).Status, (await create).Response.Message),
                     ((await update).Status, (await update).Response.Message),
                     ((await delete).Status, (await delete).Response.Message)
                 })
        {
            Assert.Equal(TopicResultStatus.Conflict, status);
            Assert.Equal(TopicRules.SubmissionClosedMessage, message);
        }
        Assert.Equal("Đề tài 1", await Query(db => db.ThesisTopics.Where(t => t.RoundId == w.RoundId).Select(t => t.Title).SingleAsync()));
        Assert.Equal(0, await Query(db => db.TopicReservations.CountAsync()));
    }

    // B05: xác nhận giữ chỗ ở X cạnh tranh ghi danh Y của cùng SV: chỉ một bên thắng, SV chỉ ở một nhóm, không treo.
    [PostgresFact]
    public async Task ConfirmingAnInvitationWhileRegisteringElsewhereLeavesTheStudentInOneGroup()
    {
        var w = await PublishedRound(students: 4, topics: 8, reservedFirst: 4);
        for (var i = 0; i < 4; i++)
        {
            var student = w.Students[i];
            var invite = await Query(db => db.TopicReservations.SingleAsync(r => r.TopicId == w.Topics[i] && r.StudentId == student.Id));
            var results = await Race(
                async () => (await Send(new ConfirmReservationCommand(student.Id, invite.Id))).Status,
                async () => (await Send(new RegisterTopicCommand(student.Id, w.Topics[4 + i], []))).Status);
            Assert.Equal(1, results.Count(r => r == TopicResultStatus.Ok));
            Assert.Equal(1, await Query(db => db.GroupMembers.CountAsync(m => m.StudentId == student.Id)));
            var holding = await Query(db => db.ThesisTopics.CountAsync(t => t.GroupId != null &&
                db.GroupMembers.Any(m => m.GroupId == t.GroupId && m.StudentId == student.Id)));
            Assert.Equal(1, holding);
        }
        await AssertInvariants(w.RoundId);
    }

    [PostgresFact]
    public async Task TwoInviteRequestsReadingTheSameCapacityNeverLeaveFourPendingInvitations()
    {
        var w = await PublishedRound(students: 4, topics: 1);
        var topicId = w.Topics[0];
        var now = DateTime.UtcNow;
        Func<Task<bool>> Invite(Person a, Person b) => async () =>
        {
            using var scope = Provider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<ITopicRepository>();
            TopicReservation R(Person p) => new() { TopicId = topicId, RoundId = w.RoundId, StudentId = p.Id, CreatedById = w.LecturerId, CreatedAt = now };
            return await repo.SaveReservationChangesAsync(topicId, 2, false, [R(a), R(b)], [], now, [], []);
        };
        var results = await Race(Invite(w.Students[0], w.Students[1]), Invite(w.Students[2], w.Students[3]));
        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(2, await Query(db => db.TopicReservations.CountAsync(r => r.TopicId == topicId && r.Status == ReservationStatus.Pending)));
    }

    // B11/R05/R06: chốt bản cuối thủ công và tạo yêu cầu sửa cuối kỳ không được cùng thắng.
    [PostgresFact]
    public async Task ManualFinalLockAndAFinalRevisionRequestCannotBothSucceed()
    {
        var w = await PublishedRound(students: 1, topics: 6);
        foreach (var topicId in w.Topics)
        {
            var versionId = Guid.NewGuid();
            await Query(async db =>
            {
                db.TopicSubmissions.Add(new TopicSubmission { Id = versionId, TopicId = topicId, Kind = SubmissionKind.Thesis, VersionNo = 1,
                    ObjectKey = $"k/{versionId}", FileName = "a.pdf", SizeBytes = 10, SubmittedById = w.Students[0].Id });
                await db.SaveChangesAsync();
                return 0;
            });
            var results = await Race(
                async () =>
                {
                    using var scope = Provider.CreateScope();
                    var repo = scope.ServiceProvider.GetRequiredService<ISubmissionRepository>();
                    return await repo.LockThesisAsync(topicId, versionId, w.Students[0].Id, DateTime.UtcNow,
                        new TopicHistoryEntry { TopicId = topicId, Action = "Chốt", CreatedAt = DateTime.UtcNow });
                },
                async () =>
                {
                    using var scope = Provider.CreateScope();
                    var repo = scope.ServiceProvider.GetRequiredService<ISubmissionRepository>();
                    return await repo.AddRequestAsync(
                        new RevisionRequest { TopicId = topicId, Kind = SubmissionKind.Final, Content = "Sửa", CreatedById = w.LecturerId, RaisedOnSubmissionId = versionId, CreatedAt = DateTime.UtcNow },
                        new TopicHistoryEntry { TopicId = topicId, Action = "Yêu cầu", CreatedAt = DateTime.UtcNow }, []);
                });
            var locked = await Query(db => db.ThesisTopics.AnyAsync(t => t.Id == topicId && t.FinalThesisSubmissionId != null));
            var open = await Query(db => db.RevisionRequests.AnyAsync(r => r.TopicId == topicId && r.Kind == SubmissionKind.Final && r.ResolvedAt == null));
            Assert.False(locked && open, "Bản cuối đã chốt nhưng vẫn còn yêu cầu sửa cuối kỳ mở.");
            Assert.Equal(locked, results[0]);
            Assert.Equal(open, results[1]);
        }
    }

    [PostgresFact]
    public async Task AcceptingAndCancellingAProposalAtTheSameTimeAppliesOneDecisionAndOneHistoryEntry()
    {
        // Cửa sổ đề xuất chỉ mở sau khi giáo vụ đã công bố danh sách; cần ít nhất một đề tài GV để công bố.
        var w = await PublishedRound(students: 1, topics: 1);
        var proposal = (await CreateProposal(w.Students[0], w.RoundId, w.LecturerId, "Đề tài tranh chấp")()).Response.Data!;

        var results = await Race(
            AcceptProposal(w.LecturerId, proposal.Id),
            CancelProposal(w.Students[0], proposal.Id));

        Assert.Single(results, result => result.Status == TopicResultStatus.Ok);
        Assert.Single(results, result => result.Status == TopicResultStatus.Conflict);
        var saved = await Query(db => db.ThesisTopics.AsNoTracking().SingleAsync(t => t.Id == proposal.Id));
        Assert.Contains(saved.Status, new[] { TopicStatus.Registered, TopicStatus.Cancelled });
        Assert.Equal(1, await Query(db => db.TopicHistoryEntries.CountAsync(entry =>
            entry.TopicId == proposal.Id && (entry.Action == "Chấp nhận đề xuất" || entry.Action == "Hủy đề xuất"))));
    }

    [PostgresFact]
    public async Task ConcurrentResubmissionAfterCancellationKeepsOneGroupAndOneActiveProposal()
    {
        // Cửa sổ đề xuất chỉ mở sau khi giáo vụ đã công bố danh sách; cần ít nhất một đề tài GV để công bố.
        var w = await PublishedRound(students: 1, topics: 1);
        var student = w.Students[0];
        var first = (await CreateProposal(student, w.RoundId, w.LecturerId, "Đề tài lần một")()).Response.Data!;
        Assert.Equal(TopicResultStatus.Ok, (await CancelProposal(student, first.Id)()).Status);

        var results = await Race(
            CreateProposal(student, w.RoundId, w.LecturerId, "Đề tài gửi lại A"),
            CreateProposal(student, w.RoundId, w.LecturerId, "Đề tài gửi lại B"));

        Assert.Single(results, result => result.Status == TopicResultStatus.Created);
        Assert.Single(results, result => result.Status == TopicResultStatus.Conflict);
        Assert.Equal(1, await Query(db => db.ThesisGroups.CountAsync(group => group.RoundId == w.RoundId)));
        Assert.Equal(1, await Query(db => db.ThesisTopics.CountAsync(topic =>
            topic.GroupId != null && topic.Status == TopicStatus.PendingApproval)));
        Assert.Equal(1, await Query(db => db.ThesisTopics.CountAsync(topic =>
            topic.GroupId != null && topic.Status == TopicStatus.Cancelled)));
    }
}
