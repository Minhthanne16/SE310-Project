using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Application;
using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Rounds;
using FluentValidation;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests.Features.Rounds;

// B08 (PDR-085 câu 16): gia hạn riêng ngày kết thúc mốc đăng ký, có lý do và audit.
public sealed class RegistrationExtensionTests : IDisposable
{
    // Dated(): mốc đăng ký 08/09–13/09/2026, mốc kế (Đề cương) bắt đầu 15/09/2026.
    private const string OldEnd = "2026-09-13";
    private const string NextStart = "2026-09-15";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly Guid _actor = Guid.NewGuid();

    public RegistrationExtensionTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IRoundRepository, RoundRepository>();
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

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<Guid> ConfiguredRound()
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto { Name = $"Đợt {Guid.NewGuid():N}", Program = "Văn bằng 1", PeriodLabel = "HK1" }));
        var id = created.Response.Data!.Id;
        Assert.Equal(RoundResultStatus.Ok, (await Send(new UpdateRoundMilestonesCommand(id, RoundWorkflowTests.Dated()))).Status);
        return id;
    }

    private Task<RoundResult<RoundDto>> Extend(Guid id, string newEnd, string reason = "Lỡ công bố đề tài") =>
        Send(new ExtendRegistrationCommand(id, new ExtendRegistrationDto { NewEndDate = newEnd, Reason = reason }, _actor));

    private static string RegistrationEnd(RoundDto round) => round.Milestones.Single(m => m.Key == "topicRegistration").EndDate;

    [Fact]
    public async Task ExtendsOnlyTheRegistrationEndDateAndAuditsAllFiveFields()
    {
        var id = await ConfiguredRound();
        var before = (await Send(new GetRoundQuery(id))).Response.Data!;

        var result = await Extend(id, "2026-09-14", "  Lỡ công bố do nghỉ lễ  ");

        Assert.Equal(RoundResultStatus.Ok, result.Status);
        var after = result.Response.Data!;
        Assert.Equal("2026-09-14", RegistrationEnd(after));
        Assert.Equal(before.Milestones.Where(m => m.Key != "topicRegistration").Select(m => (m.Key, m.StartDate, m.EndDate)),
            after.Milestones.Where(m => m.Key != "topicRegistration").Select(m => (m.Key, m.StartDate, m.EndDate)));
        var audit = await Read(db => db.RoundAuditEntries.SingleAsync(a => a.RoundId == id && a.Action == "RegistrationExtended"));
        Assert.Equal(_actor, audit.ActorUserId);
        Assert.NotEqual(default, audit.CreatedAt);
        var details = JsonDocument.Parse(audit.Details!).RootElement;
        Assert.Equal(OldEnd, details.GetProperty("oldEndDate").GetString());
        Assert.Equal("2026-09-14", details.GetProperty("newEndDate").GetString());
        Assert.Equal("Lỡ công bố do nghỉ lễ", details.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task PublishAfterTheExtensionUsesTheNewDeadlineAndTopicsAreUntouched()
    {
        var id = await ConfiguredRound();
        var topicId = await Read(async db =>
        {
            var lecturer = await RoundWorkflowTests.SeedUser(db, UserRole.Lecturer, "GVGH1", "Giảng viên", "CNPM");
            var topic = new ThesisTopic { RoundId = id, Number = 1, Title = "Đề tài", Field = "CNPM", Description = "Mô tả", SupervisorId = lecturer, Status = TopicStatus.NoGroup };
            db.ThesisTopics.Add(topic);
            await db.SaveChangesAsync();
            return topic.Id;
        });

        Assert.Equal(RoundResultStatus.Ok, (await Extend(id, NextStart)).Status);

        Assert.Equal(NextStart, RegistrationEnd((await Send(new GetRoundQuery(id))).Response.Data!));
        Assert.Equal(TopicStatus.NoGroup, await Read(db => db.ThesisTopics.Where(t => t.Id == topicId).Select(t => t.Status).SingleAsync()));
    }

    [Fact]
    public async Task RefusesOnceTopicsArePublishedAndKeepsTheOldDeadline()
    {
        var id = await ConfiguredRound();
        await Read(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == id)).TopicsPublishedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return 0;
        });

        var result = await Extend(id, "2026-09-14");

        Assert.Equal(RoundResultStatus.Conflict, result.Status);
        Assert.Equal(RoundRules.ExtendAfterPublishedMessage, result.Response.Message);
        Assert.Equal(OldEnd, RegistrationEnd((await Send(new GetRoundQuery(id))).Response.Data!));
        Assert.Equal(0, await Read(db => db.RoundAuditEntries.CountAsync(a => a.Action == "RegistrationExtended")));
    }

    [Theory]
    [InlineData("2026-09-13")] // bằng hạn cũ
    [InlineData("2026-09-12")] // nhỏ hơn hạn cũ
    public async Task RefusesANewDeadlineThatIsNotLater(string newEnd)
    {
        var id = await ConfiguredRound();

        var result = await Extend(id, newEnd);

        Assert.Equal(RoundResultStatus.Invalid, result.Status);
        Assert.Equal(OldEnd, RegistrationEnd((await Send(new GetRoundQuery(id))).Response.Data!));
    }

    [Theory]
    [InlineData(NextStart, RoundResultStatus.Ok)] // đúng ngày bắt đầu mốc kế: vẫn đúng thứ tự
    [InlineData("2026-09-16", RoundResultStatus.Invalid)] // một ngày sau ngày bắt đầu mốc kế
    public async Task ChecksTheOrderAgainstTheNextMilestoneBoundary(string newEnd, RoundResultStatus expected)
    {
        var id = await ConfiguredRound();

        var result = await Extend(id, newEnd);

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == RoundResultStatus.Ok ? newEnd : OldEnd, RegistrationEnd((await Send(new GetRoundQuery(id))).Response.Data!));
    }

    [Fact]
    public async Task RequiresAReasonOfBoundedLengthAndADate()
    {
        var id = await ConfiguredRound();

        await Assert.ThrowsAsync<ValidationException>(() => Extend(id, "2026-09-14", "  "));
        await Assert.ThrowsAsync<ValidationException>(() => Extend(id, "2026-09-14", new string('x', RoundRules.MaxExtensionReasonLength + 1)));
        await Assert.ThrowsAsync<ValidationException>(() => Extend(id, "14/09/2026"));
        Assert.Equal(RoundResultStatus.Ok, (await Extend(id, "2026-09-14", new string('x', RoundRules.MaxExtensionReasonLength))).Status);
    }

    [Fact]
    public async Task RefusesFinishedRoundsMissingRoundsAndUndatedRegistration()
    {
        var finished = await ConfiguredRound();
        await Read(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == finished)).Status = RoundStatus.Finished;
            await db.SaveChangesAsync();
            return 0;
        });
        var created = await Send(new CreateRoundCommand(new RoundInputDto { Name = "Đợt trống", Program = "Văn bằng 1", PeriodLabel = "HK1" }));

        Assert.Equal(RoundResultStatus.Conflict, (await Extend(finished, "2026-09-14")).Status);
        Assert.Equal(RoundResultStatus.NotFound, (await Extend(Guid.NewGuid(), "2026-09-14")).Status);
        Assert.Equal(RoundResultStatus.Conflict, (await Extend(created.Response.Data!.Id, "2026-09-14")).Status);
    }
}
