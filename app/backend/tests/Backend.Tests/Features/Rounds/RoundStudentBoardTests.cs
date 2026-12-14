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

// PDR-079 (P7): tab Sinh viên ở trang đợt của Giảng viên; quyền HTTP ở TopicApiTests.LecturerRoundStudentsOverHttp.
public sealed class RoundStudentBoardTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;

    public RoundStudentBoardTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new ManualTimeProvider(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero)));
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

    private async Task<TopicResult<RoundStudentBoardDto>> Board(Guid roundId, Guid lecturer, string? search = null, int? limit = null, int? offset = null)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetRoundStudentBoardQuery(roundId, lecturer, search, limit, offset));
    }

    // Đợt: A hướng dẫn đề tài 1 (2 SV), B hướng dẫn đề tài 2 (1 SV), thêm 1 SV chưa có nhóm.
    private async Task<(ScoreWorkflowTests.World W, ScoreWorkflowTests.TopicInfo Mine, ScoreWorkflowTests.TopicInfo Other, Guid Lonely)> Setup()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var mine = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 2, finalReport: false));
        var other = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        var lonely = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Student, "SVZ999", "Đặng Thị Ánh"));
        await Read(async db =>
        {
            var second = await db.ThesisTopics.SingleAsync(t => t.Id == other.Id);
            second.ReviewerId = w.E;
            second.SupervisorId = w.B;
            db.RoundParticipants.AddRange(mine.Students.Concat(other.Students).Append(lonely)
                .Select(id => new RoundParticipant { RoundId = w.RoundId, UserId = id, Kind = ParticipantKind.Student }));
            return await db.SaveChangesAsync();
        });
        return (w, mine, other, lonely);
    }

    [Fact]
    public async Task SupervisorSeesEveryStudentWithStateButOnlyOwnTopicCodes()
    {
        var (w, mine, other, lonely) = await Setup();

        var result = await Board(w.RoundId, w.A);

        Assert.Equal(TopicResultStatus.Ok, result.Status);
        var board = result.Response.Data!;
        Assert.Equal(4, board.Total);
        Assert.Equal(2, board.MaxGroupSize);
        Assert.Equal(board.Items.Select(i => i.Code).OrderBy(c => c, StringComparer.Ordinal), board.Items.Select(i => i.Code));
        Assert.All(board.Items.Where(i => mine.Students.Contains(i.Id)), i =>
        {
            Assert.Equal(RoundStudentStates.InGroup, i.State);
            Assert.Equal("DT-001", i.TopicCode);
        });
        // Nhóm của Giảng viên khác: chỉ biết "Đã có nhóm", không lộ đề tài.
        var others = board.Items.Single(i => i.Id == other.Students[0]);
        Assert.Equal(RoundStudentStates.InGroup, others.State);
        Assert.Null(others.TopicCode);
        var free = board.Items.Single(i => i.Id == lonely);
        Assert.Equal(RoundStudentStates.NoGroup, free.State);
        Assert.Null(free.TopicCode);
    }

    [Fact]
    public async Task SearchIgnoresCaseAndDiacriticsAndPages()
    {
        var (w, _, _, lonely) = await Setup();

        Assert.Equal([lonely], (await Board(w.RoundId, w.A, "dang thi anh")).Response.Data!.Items.Select(i => i.Id));
        Assert.Equal([lonely], (await Board(w.RoundId, w.A, "svz999")).Response.Data!.Items.Select(i => i.Id));
        var page = (await Board(w.RoundId, w.A, limit: 2, offset: 2)).Response.Data!;
        Assert.Equal(4, page.Total);
        Assert.Equal(2, page.Items.Count);
    }

    [Fact]
    public async Task ReviewersAndCommitteeMembersCanSeeStudentsButUnassignedLecturersCannot()
    {
        var (w, _, _, _) = await Setup();
        await Read(async db =>
        {
            var reviewer = await db.RoundParticipants.SingleAsync(p => p.RoundId == w.RoundId && p.UserId == w.C);
            reviewer.IsSupervisor = false;
            reviewer.IsReviewer = true;
            var committee = await db.RoundParticipants.SingleAsync(p => p.RoundId == w.RoundId && p.UserId == w.D);
            committee.IsSupervisor = false;
            committee.IsCommittee = true;
            var unassigned = await db.RoundParticipants.SingleAsync(p => p.RoundId == w.RoundId && p.UserId == w.E);
            unassigned.IsSupervisor = false;
            unassigned.IsReviewer = false;
            unassigned.IsCommittee = false;
            return await db.SaveChangesAsync();
        });
        var outsider = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, $"GVX{Guid.NewGuid():N}"[..12]));

        foreach (var lecturer in new[] { w.C, w.D })
        {
            var board = await Board(w.RoundId, lecturer);
            Assert.Equal(TopicResultStatus.Ok, board.Status);
            Assert.Equal(4, board.Response.Data!.Total);
            Assert.All(board.Response.Data.Items, item => Assert.Null(item.TopicCode));
        }
        Assert.Equal(TopicResultStatus.Forbidden, (await Board(w.RoundId, w.E)).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Board(w.RoundId, outsider)).Status);
        Assert.Equal(TopicResultStatus.NotFound, (await Board(Guid.NewGuid(), w.A)).Status);
    }
}
