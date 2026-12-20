using System.Net;
using System.Net.Http.Json;
using Backend.API.DemoClock;
using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

public sealed class DemoClockTests
{
    private sealed class Factory(Dictionary<string, string?> extra, string environment = "Development") : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(TestConfiguration.Values);
                config.AddInMemoryCollection(extra);
            });
            builder.ConfigureServices(services => services.RemoveBackgroundJobs());
        }
    }

    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"demo-clock-{Guid.NewGuid():N}.json");

    [Fact]
    public async Task DisabledByDefaultHasNoEndpointAndUsesSystemClock()
    {
        using var factory = new Factory(new());
        Assert.Same(TimeProvider.System, factory.Services.GetRequiredService<TimeProvider>());
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/demo/clock")).StatusCode);
    }

    [Fact]
    public async Task EnabledServesTheDefaultDateToAnyoneAndRequiresLoginToChange()
    {
        using var factory = new Factory(new() { ["DemoClock:Enabled"] = "true", ["DemoClock:StateFile"] = TempFile() });
        using var client = factory.CreateClient();
        var get = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/demo/clock");
        Assert.Equal("2026-12-20", get.GetProperty("data").GetProperty("today").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/demo/clock", new { date = "2027-01-17" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/demo/clock")).StatusCode);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void RefusesToStartOutsideDevelopment(string environment)
    {
        using var factory = new Factory(new() { ["DemoClock:Enabled"] = "true" }, environment);
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("Development", error.ToString());
    }

    [Fact]
    public void RefusesToStartOnNeon()
    {
        using var factory = new Factory(new()
        {
            ["DemoClock:Enabled"] = "true",
            ["ConnectionStrings:DefaultConnection"] = "Host=ep-x-pooler.c-2.ap-southeast-1.aws.neon.tech;Database=neondb;Username=u;Password=p"
        });
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("Neon", error.ToString());
    }

    [Fact]
    public void DateIsFixedAndShiftsNowByWholeDaysKeepingTimeOfDay()
    {
        var real = new FakeTime(new DateTimeOffset(2026, 12, 30, 5, 30, 0, TimeSpan.Zero));
        var clock = new DemoTimeProvider(real, TempFile(), new DateOnly(2026, 12, 20));
        Assert.Equal(new DateOnly(2026, 12, 20), RoundRules.TodayVietnam(clock));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 5, 30, 0, TimeSpan.Zero), clock.GetUtcNow());
        // Giờ thật trôi một giờ thì giờ giả trôi theo, ngày giữ nguyên.
        real.Advance(TimeSpan.FromHours(1));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 6, 30, 0, TimeSpan.Zero), clock.GetUtcNow());
    }

    [Fact]
    public void ChosenDateSurvivesRestartAndResetReturnsToRealTime()
    {
        var file = TempFile();
        var real = new FakeTime(new DateTimeOffset(2026, 12, 30, 5, 0, 0, TimeSpan.Zero));
        new DemoTimeProvider(real, file, new DateOnly(2026, 12, 20)).SetDate(new DateOnly(2027, 1, 17));

        var restarted = new DemoTimeProvider(real, file, new DateOnly(2026, 12, 20));
        Assert.Equal(new DateOnly(2027, 1, 17), restarted.Date);
        Assert.Equal(new DateOnly(2027, 1, 17), RoundRules.TodayVietnam(restarted));

        restarted.SetDate(null);
        Assert.Equal(real.GetUtcNow(), restarted.GetUtcNow());
        Assert.Null(new DemoTimeProvider(real, file, new DateOnly(2026, 12, 20)).Date);
    }

    [Fact]
    public void DemoRoundCoversAllNineMilestonesInOrderAndPassesTheOpenRules()
    {
        Assert.Equal(RoundRules.OrderedKeys, DemoRoundSeeder.Schedule.Select(m => m.Key).ToList());
        Assert.Equal(DemoRoundSeeder.StartDate, DemoRoundSeeder.Schedule[0].Start);
        var errors = RoundRules.ValidateMilestones(
            DemoRoundSeeder.Schedule.Select(m => (m.Key, (string?)RoundRules.FormatDate(m.Start), (string?)RoundRules.FormatDate(m.End))),
            requireAll: true);
        Assert.Empty(errors);

        var lecturers = Enumerable.Range(0, 4).Select(i => new User { Role = UserRole.Lecturer }).ToList();
        var students = Enumerable.Range(0, 10).Select(i => new User { Role = UserRole.Student }).ToList();
        var round = DemoRoundSeeder.BuildRound(lecturers, students);
        Assert.Equal(RoundStatus.Running, round.Status);
        Assert.Equal(9, round.Milestones.Count);
        Assert.Equal(4, round.Participants.Count(p => p.Kind == ParticipantKind.Lecturer));
        Assert.Equal(10, round.Participants.Count(p => p.Kind == ParticipantKind.Student));
    }

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
