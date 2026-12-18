using Backend.Application.Evaluations;
using Backend.Application.Scores;
using Backend.Domain.Entities;
using Xunit;

namespace Backend.Tests;

// P07-S01: điểm phiếu là tổng hạng mục cấp cuối (PDR-035), lệch so với Điểm KL có hệ số (PDR-066).
public sealed class ScoreRulesTests
{
    // Hai tiêu chí cha: "Nội dung" 4 điểm (hai hạng mục 2 + 2) và "Trình bày" 6 điểm (một hạng mục 6).
    private static EvaluationTemplate Template(decimal maxScore = 10m, decimal scale = 1m)
    {
        var template = new EvaluationTemplate { Name = "Mẫu", MaxScore = maxScore };
        var content = new EvaluationCriterion { TemplateId = template.Id, Name = "Nội dung", MaxScore = 4m * scale, SortOrder = 0 };
        content.SubCriteria.Add(new EvaluationSubCriterion { CriterionId = content.Id, Name = "Phương pháp", MaxScore = 2m * scale, SortOrder = 0 });
        content.SubCriteria.Add(new EvaluationSubCriterion { CriterionId = content.Id, Name = "Kết quả", MaxScore = 2m * scale, SortOrder = 1 });
        var form = new EvaluationCriterion { TemplateId = template.Id, Name = "Trình bày", MaxScore = 6m * scale, SortOrder = 1 };
        form.SubCriteria.Add(new EvaluationSubCriterion { CriterionId = form.Id, Name = "Báo cáo", MaxScore = 6m * scale, SortOrder = 0 });
        template.Criteria.Add(content);
        template.Criteria.Add(form);
        return template;
    }

    private static List<Guid> Leaves(EvaluationTemplate t) => t.Criteria.SelectMany(c => c.SubCriteria).Select(s => s.Id).ToList();

    private static List<ScoreInput> Inputs(EvaluationTemplate t, params decimal?[] scores) =>
        Leaves(t).Zip(scores, (id, s) => new ScoreInput(id, s)).ToList();

    [Fact]
    public void ScoreIsTheSumOfLeafItemsWithoutAddingParentCriteria()
    {
        var t = Template();

        var result = ScoreRules.Evaluate(t, Inputs(t, 1.5m, 2m, 5m));

        Assert.Empty(result.Errors);
        Assert.Equal(8.5m, result.Total);
        Assert.Equal(8.5m, result.Score);
        Assert.Equal(3, result.Items.Count);
    }

    [Fact]
    public void ZeroAndFullMarksAreTheBoundsOfTheScale()
    {
        var t = Template();

        Assert.Equal(0m, ScoreRules.Evaluate(t, Inputs(t, 0m, 0m, 0m)).Score);
        Assert.Equal(10m, ScoreRules.Evaluate(t, Inputs(t, 2m, 2m, 6m)).Score);
    }

    [Fact]
    public void MissingLeafItemMakesTheSheetIncomplete()
    {
        var t = Template();

        var blank = ScoreRules.Evaluate(t, Inputs(t, 1m, null, 5m));
        var omitted = ScoreRules.Evaluate(t, Inputs(t, 1m, 2m));

        Assert.Contains("Chưa chấm hạng mục \"Kết quả\" (tiêu chí \"Nội dung\").", blank.Errors);
        Assert.Contains("Chưa chấm hạng mục \"Báo cáo\" (tiêu chí \"Trình bày\").", omitted.Errors);
    }

    [Theory]
    [InlineData(2.01)]
    [InlineData(-0.5)]
    public void ItemScoreOutsideItsRangeIsRejected(double value)
    {
        var t = Template();

        var result = ScoreRules.Evaluate(t, Inputs(t, (decimal)value, 2m, 6m));

        Assert.Contains("Điểm hạng mục \"Phương pháp\" phải từ 0 đến 2.", result.Errors);
    }

    [Fact]
    public void MoreThanTwoDecimalsUnknownAndDuplicateItemsAreRejected()
    {
        var t = Template();
        var leaves = Leaves(t);

        var result = ScoreRules.Evaluate(t,
        [
            new ScoreInput(leaves[0], 1.255m), new ScoreInput(leaves[1], 1m), new ScoreInput(leaves[1], 2m),
            new ScoreInput(leaves[2], 3m), new ScoreInput(Guid.NewGuid(), 1m)
        ]);

        Assert.Contains("Điểm hạng mục \"Phương pháp\" tối đa hai chữ số thập phân.", result.Errors);
        Assert.Contains("Hạng mục \"Kết quả\" bị gửi hai lần.", result.Errors);
        Assert.Contains(ScoreRules.UnknownItemMessage, result.Errors);
    }

    [Fact]
    public void TemplateOnAnotherScaleIsConvertedToTen()
    {
        var t = Template(maxScore: 100m, scale: 10m);

        var result = ScoreRules.Evaluate(t, Inputs(t, 15m, 20m, 50m));

        Assert.Empty(result.Errors);
        Assert.Equal(85m, result.Total);
        Assert.Equal(8.5m, result.Score);
    }

    [Fact]
    public void ChairDeviatesInTheExampleOfPdr066()
    {
        // Hệ số 1 : 1 : 2 : 2, CBHD 8, CBPB 8, CTHĐ 5, TKHĐ 7: Điểm KL = 44/6 ≈ 7,33.
        var deviations = ScoreRules.Deviations(new ScoreSet(5m, 7m, 8m, 8m), new RoundGradingConfig());

        Assert.Equal([ScoreRole.Chair], deviations);
    }

    [Fact]
    public void DeviationStartsExactlyAtTheThresholdAndUsesTheRoundWeights()
    {
        // 1 : 1 : 1 : 1, điểm 4, 6, 6, 8 → Điểm KL = 6: CTHĐ và CBPB cách đúng 2,00.
        var equalWeights = new RoundGradingConfig { WeightSupervisor = 1, WeightReviewer = 1 };
        Assert.Equal([ScoreRole.Chair, ScoreRole.Reviewer], ScoreRules.Deviations(new ScoreSet(4m, 6m, 6m, 8m), equalWeights));
        // Ngay dưới ngưỡng: 4,01 và 7,99 → Điểm KL = 6, khoảng cách 1,99.
        Assert.Empty(ScoreRules.Deviations(new ScoreSet(4.01m, 6m, 6m, 7.99m), equalWeights));
    }

    [Fact]
    public void NoDeviationIsCheckedUntilAllFourScoresExist()
    {
        Assert.Empty(ScoreRules.Deviations(new ScoreSet(0m, 10m, 10m, null), new RoundGradingConfig()));
    }

    // PDR-065/008: hệ số 0 vẫn phải đủ bốn điểm; làm tròn nửa lên; lệch xét trên trung bình chưa làm tròn.
    [Fact]
    public void ZeroWeightStillNeedsAllFourScoresAndRoundingDoesNotAffectDeviation()
    {
        var noChair = new RoundGradingConfig { WeightChair = 0 };
        var three = new Dictionary<ScoreRole, decimal>
        {
            [ScoreRole.Secretary] = 7m, [ScoreRole.Supervisor] = 7m, [ScoreRole.Reviewer] = 7m
        };
        Assert.Null(ResultRules.Final(three, noChair));
        Assert.Empty(ResultRules.Deviations(three, noChair));

        // 1 : 1 : 1 : 1 → (7 + 7 + 7 + 7.5) / 4 = 7.125 → 7.1.
        var equal = new RoundGradingConfig { WeightSupervisor = 1, WeightReviewer = 1 };
        var four = new Dictionary<ScoreRole, decimal>(three) { [ScoreRole.Chair] = 7.5m };
        Assert.Equal(7.125m, ResultRules.Raw(four, equal));
        Assert.Equal(7.1m, ResultRules.Final(four, equal));

        // Ngưỡng 0,374: 7.5 cách trung bình chưa làm tròn 0,375 (lệch), cách số đã làm tròn 7,1 là 0,4: vẫn xét trên giá trị chưa làm tròn.
        equal.DeviationThreshold = 0.374m;
        Assert.Contains(ResultRules.Deviations(four, equal), d => d.Role == ScoreRole.Chair);
    }

    [Theory]
    [InlineData(ScoreRole.Supervisor, GradingRole.Supervisor)]
    [InlineData(ScoreRole.Reviewer, GradingRole.Reviewer)]
    [InlineData(ScoreRole.Chair, GradingRole.Committee)]
    [InlineData(ScoreRole.Secretary, GradingRole.Committee)]
    public void ChairAndSecretaryShareTheCommitteeTemplate(ScoreRole role, GradingRole templateRole)
    {
        Assert.Equal(templateRole, ScoreRules.TemplateRole(role));
    }
}
