using Main.ViewModels;
namespace MvvmRegression;
internal static class StatisticsTests
{
    [Case("Statistics")]
    public static async Task ExcludedPassDoesNotInflateYieldInAnySummary()
    {
        using var f = new Fixture();
        await f.Load("COLCT:4\nROWCT:1\nRowData:001 $$$ $$$ 002\n");
        f.Session.RuleRows.Single(row => row.Symbol == "$$$").Category = WaferMap.Models.BinCategory.Pass;
        f.Session.ApplyRuleChanges();
        f.Session.SetSelection(new[] { 0, 1, 2, 3 });
        foreach (var stats in new[] { f.Session.Statistics, f.Session.FilteredStatistics, f.Session.SelectionStatistics })
        {
            Assert.That(stats.PassCount == 3 && stats.FailCount == 1, "排除良率不能减少分类总数");
            Assert.That(stats.HasDieCount == 2 && stats.YieldPercent == 50, "良率只应使用参与计算的 Pass 芯片");
        }
    }

    [Case("Statistics")]
    public static async Task ExcludedNoDieDoesNotSubtractYieldDenominatorTwice()
    {
        using var f = new Fixture();
        await f.Load("X:3\nY:1\n$ K .\n");
        f.Session.RuleRows.Single(row => row.Symbol == ".").ExcludeFromYield = true;
        f.Session.ApplyRuleChanges();
        Assert.That(f.Session.Statistics.NoDieCount == 1 && f.Session.Statistics.HasDieCount == 2);
        Assert.That(f.Session.Statistics.YieldPercent == 50, "空芯片只能排除一次");
    }

    [Case("Statistics")]
    public static async Task AllExcludedPassHasZeroYield()
    {
        using var f = new Fixture();
        await f.Load("COLCT:2\nROWCT:1\nRowData:$$$ $$$\n");
        f.Session.RuleRows.Single(row => row.Symbol == "$$$").Category = WaferMap.Models.BinCategory.Pass;
        f.Session.ApplyRuleChanges();
        Assert.That(f.Session.Statistics.PassCount == 2 && f.Session.Statistics.HasDieCount == 0);
        Assert.That(f.Session.Statistics.YieldPercent == 0);
    }

    [Case("Statistics")]
    public static async Task NamedRowDataUsesFilePassDefinitions()
    {
        using var f = new Fixture();
        await f.Load("Column Count:4\nRow Count:1\nBinInformation:3, 1, PASS\nBinInformation:6, 1, PASS\nRow Data:.36.\n");
        Assert.That(f.Session.Statistics.PassCount == 2 && f.Session.Statistics.NoDieCount == 2);
        await f.Session.SaveModifiedAsync(f.File("roundtrip.txt"));
        await f.Session.LoadFileAsync(f.File("roundtrip.txt"));
        Assert.That(f.Session.Statistics.PassCount == 2 && f.Session.Statistics.NoDieCount == 2);
    }
    [Case("Statistics")]
    public static async Task SummaryWarningsAndSavedHeaders()
    {
        using var f = new Fixture(); var vm = new StatisticsViewModel(f.Session);
        Assert.That(vm.FileSummary.Contains("尚未打开"));
        await f.Load("PASS:9\nFAIL:8\nX:2\nY:1\n$ K\n");
        vm.Refresh(); Assert.That(vm.WarningText.Contains("PASS=9") && vm.ActualStatistics.Contains("Pass: 1"));
        f.Session.SetSelection(new[] { 0 }); vm.Refresh(); Assert.That(vm.SelectionStatistics.Contains("选中总数: 1"));
        vm.SetSavedHeaderStatistics(true); Assert.That(vm.HeaderStatistics.Contains("PASS: 1") && !vm.WarningText.Contains("PASS=9"));
    }
}
