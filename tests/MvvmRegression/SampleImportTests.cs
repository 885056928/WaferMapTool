using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Main.ViewModels;
using WaferMap.Models;
namespace MvvmRegression;
internal static class SampleImportTests
{
    private sealed record Expected(string File, int Width, int Height, Dictionary<string, int> Counts, string Hash);
    private static string RepositoryRoot()
    {
        var path = new DirectoryInfo(AppContext.BaseDirectory);
        while (path is not null && !System.IO.File.Exists(Path.Combine(path.FullName, "WaferMapTool.sln"))) path = path.Parent;
        return path?.FullName ?? throw new Exception("Cannot find repository sample fixtures");
    }
    [Case("Samples")]
    public static async Task EverySamplePreservesDimensionsSymbolsAndOrder()
    {
        var root = RepositoryRoot();
        var expected = JsonSerializer.Deserialize<Expected[]>(System.IO.File.ReadAllText(Path.Combine(root, "tests/MvvmRegression/sample-import-expectations.json")))!;
        Assert.That(expected.Length == 18);
        foreach (var item in expected)
        {
            using var f = new Fixture();
            var path = Path.Combine(root, "samples", item.File); Assert.That(System.IO.File.Exists(path), $"Missing sample: {item.File}");
            await f.Session.LoadFileAsync(path); Check(f.Session.CurrentDocument!, item);
            Assert.That(f.Session.RuleRows.Where(row => row.Category == BinCategory.Fail).All(row => !row.IsConfirmed) || item.File == "MAP File.txt");
            if (item.File.StartsWith("678")) Assert.That(f.Session.CurrentDocument!.Metadata.AdditionalHeaders.ContainsKey("SourceDeclaredDimensions"));
            if (item.File.StartsWith("KPR") || item.File.StartsWith("KQ")) Assert.That(f.Session.CurrentDocument!.Metadata.AdditionalHeaders.ContainsKey("ImportWarning"));
            await f.Session.SaveModifiedAsync(f.File("normalized.txt"));
            var fresh = new WaferMap.ViewModels.WaferMapSession(f.File("fresh.json")); await fresh.LoadFileAsync(f.File("normalized.txt")); Check(fresh.CurrentDocument!, item);
            foreach (var rule in f.Session.CurrentRules.Rules.Values)
            {
                var restored = fresh.CurrentRules.GetRule(rule.Symbol);
                Assert.That(rule.Category == restored.Category && rule.ExcludeFromYield == restored.ExcludeFromYield && rule.IsConfirmed == restored.IsConfirmed, item.File + " rule changed");
            }
        }
    }
    private static void Check(WaferMapDocument document, Expected item)
    {
        Assert.That(document.Width == item.Width && document.Height == item.Height && document.Format == WaferMapFormat.RowData, item.File + " dimensions");
        var counts = document.CellSymbolIds.ToArray().GroupBy(id => document.Symbols[id]).ToDictionary(group => group.Key, group => group.Count());
        Assert.That(counts.Count == item.Counts.Count && item.Counts.All(pair => counts.GetValueOrDefault(pair.Key) == pair.Value), item.File + " counts");
        var tokens = document.CellSymbolIds.ToArray().Select(id => document.Symbols[id] + "\0");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(tokens)))).ToLowerInvariant();
        Assert.That(hash == item.Hash, item.File + " matrix ordering");
    }
    [Case("Import")]
    public static async Task RealWindowImportControlsAndPreviewBindings()
    {
        using var f = new Fixture(); await f.Load(); var dialogs = new Dialogs();
        var window = new Main.MainWindow(f.Session, dialogs) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        try
        {
            window.Show(); ((FrameworkElement)window.FindName("SidePanelRegion")).Visibility = Visibility.Visible;
            var tabs = (TabControl)window.FindName("DetailsTabControl"); tabs.SelectedItem = tabs.Items.Cast<TabItem>().Single(tab => (string)tab.Header == "文本解析");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var vm = (MainWindowViewModel)window.DataContext;
            ((ComboBox)window.FindName("ImportModeBox")).SelectedIndex = 1;
            ((TextBox)window.FindName("ImportPrefixesBox")).Text = "DataRow:";
            Assert.That(vm.Configuration.TextImport.ModeIndex == 1 && vm.Configuration.TextImport.RowPrefixesText == "DataRow:");
            vm.Configuration.NewBinSymbol = "1"; vm.Configuration.AddBinCommand.Execute(null);
            vm.Configuration.RuleRows.Single(row => row.Symbol == "1").Category = BinCategory.Pass;
            System.IO.File.WriteAllText(f.File("preview.txt"), "DataRow:11\nDataRow:11"); dialogs.Paths.Enqueue(f.File("preview.txt"));
            var task = vm.Configuration.TextImport.PreviewCommand.ExecuteAsync();
            Assert.That(!((ComboBox)window.FindName("ImportModeBox")).IsEnabled);
            await task;
            Assert.That(vm.Configuration.TextImport.PreviewSummary.Contains("2 列 × 2 行") && f.Session.CurrentDocument!.Width == 2 && f.Session.CurrentDocument.Height == 1);
            if (Environment.GetEnvironmentVariable("WAFERMAP_IMPORT_PREVIEW") is { Length: > 0 } path)
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32); bitmap.Render(window);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using var stream = System.IO.File.Create(path); encoder.Save(stream);
            }
        }
        finally { window.Close(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); }
    }
}
