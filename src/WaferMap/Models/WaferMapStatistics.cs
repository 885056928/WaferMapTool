namespace WaferMap.Models;

public sealed record WaferMapStatistics(
    int TotalCells,
    int NoDieCount,
    int HasDieCount,
    int PassCount,
    int FailCount,
    int CustomCount,
    IReadOnlyDictionary<string, int> BinCounts)
{
    public int StatisticsIncludedCells { get; init; }

    public double YieldPercent => HasDieCount == 0 ? 0 : PassCount * 100d / HasDieCount;

    public static WaferMapStatistics Empty { get; } = new(
        0,
        0,
        0,
        0,
        0,
        0,
        new Dictionary<string, int>(StringComparer.Ordinal));
}
