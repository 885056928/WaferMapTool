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

    /// <summary>Pass 总数中不参与良率计算的数量；默认零以保留既有构造调用的语义。</summary>
    public int ExcludedPassCount { get; init; }

    public double YieldPercent => HasDieCount == 0 ? 0 : (PassCount - ExcludedPassCount) * 100d / HasDieCount;

    public static WaferMapStatistics Empty { get; } = new(
        0,
        0,
        0,
        0,
        0,
        0,
        new Dictionary<string, int>(StringComparer.Ordinal));
}
