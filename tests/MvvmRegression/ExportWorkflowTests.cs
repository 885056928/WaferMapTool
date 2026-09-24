using Main.ViewModels;
using Main.Services;
using WaferMap.Services;
using SkiaSharp;
namespace MvvmRegression;
internal static class ExportWorkflowTests
{
    [Case("Export")]
    public static async Task DisabledCancellationAndCommitFailure()
    {
        using var f = new Fixture(); var dialogs = new Dialogs(); var edits = new Edits();
        using var vm = new MainWindowViewModel(f.Session, dialogs, edits, new TestPresenter(), new());
        Assert.That(!vm.ExportCsvCommand.CanExecute(null));
        await f.Load();
        await vm.ExportCsvCommand.ExecuteAsync();
        Assert.That(vm.IsInteractionEnabled && dialogs.Information.Count == 0);
        dialogs.Paths.Enqueue(f.File("cancel.png")); await vm.ExportPngCommand.ExecuteAsync();
        Assert.That(!File.Exists(f.File("cancel.png")));
        edits.CanCommit = false; dialogs.Paths.Enqueue(f.File("blocked.csv"));
        await vm.ExportCsvCommand.ExecuteAsync(); Assert.That(!File.Exists(f.File("blocked.csv")));
    }
    [Case("Export")]
    public static async Task OutputFailureRecoveryDuplicateAndBusyClose()
    {
        using var f = new Fixture(); await f.Load(); var dialogs = new Dialogs();
        using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), new TestPresenter(), new());
        dialogs.Paths.Enqueue(f.Root); await vm.ExportCsvCommand.ExecuteAsync();
        Assert.That(dialogs.Errors.Count == 1 && vm.IsInteractionEnabled);
        dialogs.Paths.Enqueue(f.File("out.csv"));
        var pending = vm.ExportCsvCommand.ExecuteAsync();
        Assert.That(!vm.IsInteractionEnabled && !await vm.RequestCloseAsync());
        await vm.ExportCsvCommand.ExecuteAsync(); await pending;
        Assert.That(File.ReadAllText(f.File("out.csv")).Contains("0,0,0,0,$,Pass") && dialogs.Information.Count == 1 && vm.IsInteractionEnabled);
    }
    [Case("Export")]
    public static async Task PngModesUsePresenterDimensions()
    {
        using var f = new Fixture(); await f.Load(); var dialogs = new Dialogs();
        using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), new TestPresenter(), new());
        foreach (var mode in new[] { PngExportMode.FullMap, PngExportMode.CurrentView })
        {
            var path = f.File(mode + ".png");
            dialogs.Paths.Enqueue(path); dialogs.Png = new(mode, 1, false, false);
            await vm.ExportPngCommand.ExecuteAsync();
            using var bitmap = SKBitmap.Decode(path);
            Assert.That(bitmap is not null && bitmap.Width == (mode == PngExportMode.FullMap ? 48 : 80));
        }
    }
}
