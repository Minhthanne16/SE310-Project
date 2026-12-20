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
// PDR-089: tab Thành viên ở trang đợt của Sinh viên; quyền HTTP ở TopicApiTests.StudentRoundMembersOverHttp.
public sealed class RoundMembersTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;

    public RoundMembersTests()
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

    private async Task<RoundResult<RoundMembersDto>> Members(Guid roundId, Guid student)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetRoundMembersQuery(roundId, student));
    }

    [Fact]
    public async Task StudentOfTheRoundSeesLecturersAndStudentsWithoutContactData()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var mine = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 2, finalReport: false));
        await Read(async db =>
        {
            db.RoundParticipants.AddRange(mine.Students.Select(id => new RoundParticipant { RoundId = w.RoundId, UserId = id, Kind = ParticipantKind.Student }));
            return await db.SaveChangesAsync();
        });

        var result = await Members(w.RoundId, mine.Students[0]);

        Assert.Equal(RoundResultStatus.Ok, result.Status);
        var data = result.Response.Data!;
        Assert.Equal(mine.Students.Length, data.Students.Count);
        Assert.Equal(data.Students.Select(s => s.Code).OrderBy(c => c, StringComparer.Ordinal), data.Students.Select(s => s.Code));
        Assert.NotEmpty(data.Lecturers);
        Assert.Contains(data.Lecturers, l => l.Id == w.A);
        var json = System.Text.Json.JsonSerializer.Serialize(data);
        Assert.DoesNotContain("@example.com", json);
        Assert.DoesNotContain("mail", json, StringComparison.OrdinalIgnoreCase);
        // Vai trò HD/PB/HĐ của Giảng viên không lộ cho Sinh viên (OQ-045(c)).
        Assert.DoesNotContain("Reviewer", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OutsiderMissingRoundDraftRoundAndNonStudentGetNotFound()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var mine = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        var outsider = await Read(db => RoundWorkflowTests.SeedUser(db, UserRole.Student, "SVOUT01", "Ngoài đợt"));
        await Read(async db =>
        {
            db.RoundParticipants.Add(new RoundParticipant { RoundId = w.RoundId, UserId = mine.Students[0], Kind = ParticipantKind.Student });
            return await db.SaveChangesAsync();
        });

        Assert.Equal(RoundResultStatus.Ok, (await Members(w.RoundId, mine.Students[0])).Status);
        Assert.Equal(RoundResultStatus.NotFound, (await Members(w.RoundId, outsider)).Status);
        Assert.Equal(RoundResultStatus.NotFound, (await Members(Guid.NewGuid(), mine.Students[0])).Status);
        Assert.Equal(RoundResultStatus.NotFound, (await Members(w.RoundId, w.A)).Status);

        await Read(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).Status = RoundStatus.Draft;
            return await db.SaveChangesAsync();
        });
        Assert.Equal(RoundResultStatus.NotFound, (await Members(w.RoundId, mine.Students[0])).Status);
    }
}
