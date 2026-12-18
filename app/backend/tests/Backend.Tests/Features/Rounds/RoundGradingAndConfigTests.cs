using Backend.Application;
using Backend.Application.Rounds;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Rounds;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests.Features.Rounds;

public sealed class RoundGradingAndConfigTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;

    public RoundGradingAndConfigTests()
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

    [Fact]
    public void ThesisScore_CalculatesWeightedScoreAndRoundsCorrectly()
    {
        // Ví dụ trong plan: 8, 7, 9, 6 với hệ số 1, 1, 2, 2 -> 7.50
        var cfg = new RoundGradingConfig
        {
            WeightChair = 1,
            WeightSecretary = 1,
            WeightSupervisor = 2,
            WeightReviewer = 2
        };
        var score = ThesisScore.Calculate(8m, 7m, 9m, 6m, cfg);
        Assert.Equal(7.50m, score);

        // Mặc định (1, 1, 2, 2)
        var defaultScore = ThesisScore.Calculate(8m, 7m, 9m, 6m);
        Assert.Equal(7.50m, defaultScore);

        // Làm tròn nửa lên: ví dụ 1, 1, 1, 1 chia 4
        // (8 + 7 + 8 + 6) / 4 = 29 / 4 = 7.25 → 7.3 (một chữ số)
        var equalCfg = new RoundGradingConfig { WeightChair = 1, WeightSecretary = 1, WeightSupervisor = 1, WeightReviewer = 1 };
        Assert.Equal(7.3m, ThesisScore.Calculate(8m, 7m, 8m, 6m, equalCfg));
    }

    [Theory]
    [InlineData(10.00, ThesisGrade.Excellent)]
    [InlineData(9.00, ThesisGrade.Excellent)]
    [InlineData(8.99, ThesisGrade.Good)]
    [InlineData(8.00, ThesisGrade.Good)]
    [InlineData(7.99, ThesisGrade.Fair)]
    [InlineData(7.00, ThesisGrade.Fair)]
    [InlineData(6.95, ThesisGrade.Average)]
    [InlineData(5.00, ThesisGrade.Average)]
    [InlineData(4.99, ThesisGrade.Failed)]
    [InlineData(0.00, ThesisGrade.Failed)]
    public void ThesisGrade_ClassifiesCorrectlyAtBoundaries(decimal score, string expectedGrade)
    {
        Assert.Equal(expectedGrade, ThesisGrade.Classify(score, new RoundGradingConfig()));
    }

    [Fact]
    public async Task UpdatingMaxGroupSizeOrGradingWhenRunningIsBlocked()
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt kiểm tra khóa cấu hình",
            Program = "Văn bằng 1",
            PeriodLabel = "HK1 2026-2027"
        }));
        var roundId = created.Response.Data!.Id;

        // Điền mốc và mở đợt
        var datedMilestones = RoundWorkflowTests.Dated();
        await Send(new UpdateRoundMilestonesCommand(roundId, datedMilestones));
        var openResult = await Send(new OpenRoundCommand(roundId));
        Assert.Equal(RoundResultStatus.Ok, openResult.Status);

        // 1. Sửa MaxGroupSize khi Running -> bị chặn
        var updateInfoResult = await Send(new UpdateRoundCommand(roundId, new RoundInfoDto
        {
            Name = "Đợt kiểm tra khóa cấu hình",
            Program = "Văn bằng 1",
            PeriodLabel = "HK1 2026-2027",
            MaxGroupSize = 1
        }));
        Assert.Equal(RoundResultStatus.Conflict, updateInfoResult.Status);
        Assert.Equal("Đợt đã mở, không sửa số sinh viên tối đa.", updateInfoResult.Response.Message);

        // 2. Sửa Cấu hình điểm khi Running -> bị chặn
        var updateGradingResult = await Send(new UpdateRoundGradingCommand(roundId, new UpdateRoundGradingDto
        {
            WeightChair = 2,
            WeightSecretary = 2,
            WeightSupervisor = 3,
            WeightReviewer = 3,
            DeviationThreshold = 1.5m
        }));
        Assert.Equal(RoundResultStatus.Conflict, updateGradingResult.Status);
        Assert.Equal("Đợt đã mở nên không sửa cấu hình điểm được nữa.", updateGradingResult.Response.Message);
    }

    [Fact]
    public async Task CreateRound_UsesProgramDefaults_WhenAvailable()
    {
        // Lưu cấu hình mặc định cho Thạc sĩ
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.ProgramRoundDefaults.Add(new ProgramRoundDefaults
            {
                Program = "Thạc sĩ",
                MaxGroupSize = 1,
                WeightChair = 2,
                WeightSecretary = 2,
                WeightSupervisor = 3,
                WeightReviewer = 3,
                DeviationThreshold = 1.5m
            });
            await db.SaveChangesAsync();
        }

        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt Thạc sĩ K2026",
            Program = "Thạc sĩ",
            PeriodLabel = "K2026"
        }));
        Assert.Equal(RoundResultStatus.Created, created.Status);
        var round = created.Response.Data!;
        Assert.Equal(1, round.MaxGroupSize);
        Assert.Equal(2m, round.Grading.WeightChair);
        Assert.Equal(2m, round.Grading.WeightSecretary);
        Assert.Equal(3m, round.Grading.WeightSupervisor);
        Assert.Equal(3m, round.Grading.WeightReviewer);
        Assert.Equal(1.5m, round.Grading.DeviationThreshold);
    }

    [Fact]
    public async Task UpdatingGrading_WithSaveAsProgramDefault_SavesProgramDefaults()
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt VB2 K2026",
            Program = "Văn bằng 2",
            PeriodLabel = "K2026"
        }));
        var roundId = created.Response.Data!.Id;

        var updateResult = await Send(new UpdateRoundGradingCommand(roundId, new UpdateRoundGradingDto
        {
            WeightChair = 0m,
            WeightSecretary = 1m,
            WeightSupervisor = 2m,
            WeightReviewer = 2m,
            DeviationThreshold = 1.8m,
            SaveAsProgramDefault = true
        }));
        Assert.Equal(RoundResultStatus.Ok, updateResult.Status);
        Assert.Equal(0m, updateResult.Response.Data!.Grading.WeightChair);

        // Lấy lại defaults của Văn bằng 2 (giữ nguyên hệ số 0, không bị mặc định cột ghi đè)
        var defaults = await Send(new GetProgramDefaultsQuery("Văn bằng 2"));
        Assert.True(defaults.Success);
        Assert.Equal(0m, defaults.Data!.WeightChair);
        Assert.Equal(1m, defaults.Data.WeightSecretary);
        Assert.Equal(2m, defaults.Data.WeightSupervisor);
        Assert.Equal(2m, defaults.Data.WeightReviewer);
        Assert.Equal(1.8m, defaults.Data.DeviationThreshold);
    }

    [Theory]
    [InlineData(0, 1, 2, 2, true)]
    [InlineData(100, 100, 100, 100, true)]
    [InlineData(1.5, 1.5, 2.5, 2.5, false)]
    [InlineData(-1, 1, 2, 2, false)]
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(101, 1, 2, 2, false)]
    public void UpdateRoundGradingValidator_EnforcesIntegerWeightsInRange0To100WithPositiveSum(
        decimal chair, decimal secretary, decimal supervisor, decimal reviewer, bool expectedValid)
    {
        var validator = new UpdateRoundGradingValidator();
        var result = validator.Validate(new UpdateRoundGradingCommand(Guid.NewGuid(), new UpdateRoundGradingDto
        {
            WeightChair = chair,
            WeightSecretary = secretary,
            WeightSupervisor = supervisor,
            WeightReviewer = reviewer,
            DeviationThreshold = 2m
        }));
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateRoundGradingValidator_RejectsDecimalExtremesWithoutOverflow(bool negative)
    {
        var weight = negative ? decimal.MinValue : decimal.MaxValue;
        var result = new UpdateRoundGradingValidator().Validate(new UpdateRoundGradingCommand(Guid.NewGuid(), new UpdateRoundGradingDto
        {
            WeightChair = weight, WeightSecretary = weight, WeightSupervisor = weight, WeightReviewer = weight
        }));
        Assert.False(result.IsValid);
        foreach (var field in new[] { "WeightChair", "WeightSecretary", "WeightSupervisor", "WeightReviewer" })
            Assert.Contains(result.Errors, error => error.PropertyName == $"Input.{field}");
    }

    [Theory]
    [InlineData(9.50, ThesisGrade.Excellent)]
    [InlineData(9.49, ThesisGrade.Good)]
    [InlineData(8.25, ThesisGrade.Good)]
    [InlineData(8.24, ThesisGrade.Fair)]
    [InlineData(6.50, ThesisGrade.Fair)]
    [InlineData(6.49, ThesisGrade.Average)]
    [InlineData(4.00, ThesisGrade.Average)]
    [InlineData(3.99, ThesisGrade.Failed)]
    public void ThesisGrade_UsesBoundsOfTheRound(decimal score, string expectedGrade)
    {
        var cfg = new RoundGradingConfig { ExcellentMin = 9.5m, GoodMin = 8.25m, FairMin = 6.5m, AverageMin = 4m };
        Assert.Equal(expectedGrade, ThesisGrade.Classify(score, cfg));
    }

    private async Task<Guid> CreateDraft(string name, string program = "Văn bằng 1", string? copyFromId = null)
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = name,
            Program = program,
            PeriodLabel = "K2026",
            CopyFromId = copyFromId
        }));
        return created.Response.Data!.Id;
    }

    private static UpdateRoundGradingDto Bounds(decimal? excellent, decimal? good, decimal? fair, decimal? average, bool asDefault = false) => new()
    {
        ExcellentMin = excellent,
        GoodMin = good,
        FairMin = fair,
        AverageMin = average,
        SaveAsProgramDefault = asDefault
    };

    private static void AssertBounds(RoundGradingDto grading, decimal excellent, decimal good, decimal fair, decimal average) =>
        Assert.Equal((excellent, good, fair, average), (grading.ExcellentMin, grading.GoodMin, grading.FairMin, grading.AverageMin));

    [Fact]
    public async Task GradeBounds_DefaultSaveAndKeptWhenOmitted()
    {
        var id = await CreateDraft("Đợt cận mặc định");
        AssertBounds((await Send(new GetRoundQuery(id))).Response.Data!.Grading, 9m, 8m, 7m, 5m);

        var saved = await Send(new UpdateRoundGradingCommand(id, Bounds(9.5m, 8.25m, 6.5m, 4m)));
        Assert.Equal(RoundResultStatus.Ok, saved.Status);

        // Caller cũ không gửi cận thì giữ giá trị đang có.
        await Send(new UpdateRoundGradingCommand(id, new UpdateRoundGradingDto { DeviationThreshold = 1.5m }));
        AssertBounds((await Send(new GetRoundQuery(id))).Response.Data!.Grading, 9.5m, 8.25m, 6.5m, 4m);
    }

    [Fact]
    public async Task GradeBounds_ProgramDefaultAndCopyApplyToNewRounds()
    {
        var id = await CreateDraft("Đợt nguồn", "Văn bằng 2");
        // Cận 0 là hợp lệ và không bị giá trị mặc định của cột ghi đè khi thêm mới.
        await Send(new UpdateRoundGradingCommand(id, Bounds(9.25m, 7.75m, 6m, 0m, asDefault: true)));

        var defaults = (await Send(new GetProgramDefaultsQuery("Văn bằng 2"))).Data!;
        Assert.Equal((9.25m, 7.75m, 6m, 0m), (defaults.ExcellentMin, defaults.GoodMin, defaults.FairMin, defaults.AverageMin));

        var fromDefault = await CreateDraft("Đợt từ mặc định", "Văn bằng 2");
        AssertBounds((await Send(new GetRoundQuery(fromDefault))).Response.Data!.Grading, 9.25m, 7.75m, 6m, 0m);

        var copy = await CreateDraft("Đợt sao chép", "Văn bằng 1", id.ToString());
        AssertBounds((await Send(new GetRoundQuery(copy))).Response.Data!.Grading, 9.25m, 7.75m, 6m, 0m);
    }

    [Theory]
    [InlineData(8.0, 8.0, 7.0, 5.0)]
    [InlineData(9.0, 8.0, 5.0, 5.0)]
    [InlineData(9.0, 6.0, 7.0, 5.0)]
    // Chỉ gửi một cận nhưng vi phạm thứ tự so với cận đang lưu.
    [InlineData(null, 9.0, null, null)]
    public async Task GradeBounds_NotStrictlyDecreasingIsRejected(double? excellent, double? good, double? fair, double? average)
    {
        var id = await CreateDraft("Đợt sai thứ tự");
        var result = await Send(new UpdateRoundGradingCommand(id,
            Bounds((decimal?)excellent, (decimal?)good, (decimal?)fair, (decimal?)average)));

        Assert.Equal(RoundResultStatus.Invalid, result.Status);
        AssertBounds((await Send(new GetRoundQuery(id))).Response.Data!.Grading, 9m, 8m, 7m, 5m);
    }

    [Theory]
    [InlineData(10.01)]
    [InlineData(-0.01)]
    [InlineData(4.555)]
    public async Task GradeBounds_OutOfRangeOrTooManyDecimalsIsRejected(double value)
    {
        var id = await CreateDraft("Đợt sai giá trị");
        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            Send(new UpdateRoundGradingCommand(id, Bounds(null, null, null, (decimal)value))));
    }
}
