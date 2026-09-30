using Main.ViewModels;
namespace MvvmRegression;
internal static class StatisticsTests
{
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
