namespace Backend.Domain.Entities;

public class RoundGradingConfig
{
    public decimal WeightChair { get; set; } = 1;
    public decimal WeightSecretary { get; set; } = 1;
    public decimal WeightSupervisor { get; set; } = 2;
    public decimal WeightReviewer { get; set; } = 2;
    public decimal DeviationThreshold { get; set; } = 2;
    // PDR-065: cận dưới các mức xếp loại, giảm dần; dưới AverageMin là Không đạt.
    public decimal ExcellentMin { get; set; } = 9;
    public decimal GoodMin { get; set; } = 8;
    public decimal FairMin { get; set; } = 7;
    public decimal AverageMin { get; set; } = 5;

    public RoundGradingConfig Clone() => new()
    {
        WeightChair = WeightChair,
        WeightSecretary = WeightSecretary,
        WeightSupervisor = WeightSupervisor,
        WeightReviewer = WeightReviewer,
        DeviationThreshold = DeviationThreshold,
        ExcellentMin = ExcellentMin,
        GoodMin = GoodMin,
        FairMin = FairMin,
        AverageMin = AverageMin
    };
}
