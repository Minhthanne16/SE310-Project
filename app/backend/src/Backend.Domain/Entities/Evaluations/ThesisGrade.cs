namespace Backend.Domain.Entities;

// PDR-065: Xếp loại so với Điểm KL đã làm tròn, theo cận dưới của đợt.
public static class ThesisGrade
{
    public const string Excellent = "Xuất sắc";
    public const string Good = "Giỏi";
    public const string Fair = "Khá";
    public const string Average = "Trung bình";
    public const string Failed = "Không đạt";

    public static string Classify(decimal score, RoundGradingConfig config) =>
        score >= config.ExcellentMin ? Excellent
        : score >= config.GoodMin ? Good
        : score >= config.FairMin ? Fair
        : score >= config.AverageMin ? Average
        : Failed;
}
