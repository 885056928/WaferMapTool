using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Diagnostics;
using Main.ViewModels;
namespace MvvmRegression;
internal static class WindowIntegrationTests
{
    public static async Task SampleStartupAndClose(string path)
    {
        using var f = new Fixture(); var dialogs = new Dialogs();
        var window = new Main.MainWindow(f.Session, dialogs) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        window.Show();
        await window.LoadFileAsync(Path.GetFullPath(path));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.That(f.Session.CurrentDocument is not null && dialogs.Errors.Count == 0);
        var closed = new TaskCompletionSource();
        window.Closed += (_, _) => closed.SetResult();
        window.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
    [Case("Window")]
    public static async Task PendingGridEditExportsAndBusyCloseIsRejected()
    {
        using var f = new Fixture(); await f.Load(); var dialogs = new Dialogs();
        var trace = new BindingErrors();
        PresentationTraceSources.DataBindingSource.Listeners.Add(trace);
        var oldLevel = PresentationTraceSources.DataBindingSource.Switch.Level;
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        var window = new Main.MainWindow(f.Session, dialogs) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        try
        {
            window.Show();
            ((FrameworkElement)window.FindName("SidePanelRegion")).Visibility = Visibility.Visible;
            ((TabControl)window.FindName("DetailsTabControl")).SelectedIndex = 1;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var vm = (MainWindowViewModel)window.DataContext;
            var grid = (DataGrid)window.FindName("RulesGrid");
            grid.SelectedItem = grid.Items[0];
            grid.CurrentCell = new DataGridCellInfo(grid.Items[0], grid.Columns[2]);
            grid.ScrollIntoView(grid.Items[0], grid.Columns[2]);
            grid.UpdateLayout();
            Assert.That(grid.BeginEdit(), "grid did not begin editing");
            grid.UpdateLayout();
            var editor = Descendants<TextBox>(grid).First();
            editor.Focus();
            editor.Text = "pending-name";
            Assert.That(vm.Configuration.RuleRows[0].DisplayName == "pending-name");
            dialogs.Paths.Enqueue(f.File("pending.csv"));
            var pending = vm.ExportCsvCommand.ExecuteAsync();
            Assert.That(!vm.IsInteractionEnabled && !((Grid)window.Content).IsEnabled);
            window.Close();
            Assert.That(window.IsVisible, "busy close must be rejected");
            await pending;
            Assert.That(File.ReadAllText(f.File("pending.csv")).Contains("pending-name"));
            Assert.That(((Grid)window.Content).IsEnabled && dialogs.Errors.Count == 0);
            foreach (var tab in ((TabControl)window.FindName("DetailsTabControl")).Items.Cast<TabItem>())
            {
                tab.IsSelected = true; await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
            Assert.That(trace.Messages.Count == 0, string.Join(Environment.NewLine, trace.Messages));
        }
        finally
        {
            dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Discard); window.Close();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            PresentationTraceSources.DataBindingSource.Listeners.Remove(trace);
            PresentationTraceSources.DataBindingSource.Switch.Level = oldLevel;
        }
    }
    [Case("Window")]
    public static async Task DialogBindingsFollowViewModels()
    {
        var png = new Main.Views.PngExportOptionsDialog();
        var color = new Main.Views.BinColorDialog("#123456");
        foreach (var window in new Window[] { png, color })
        {
            window.ShowActivated = false; window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual; window.Left = -10000;
            window.Show();
        }
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var pngVm = (PngExportOptionsViewModel)png.DataContext;
        ((TextBox)png.FindName("ScaleTextBox")).Text = "3";
        ((RadioButton)png.FindName("CurrentViewRadio")).IsChecked = true;
        Assert.That(pngVm.ScaleText == "3" && pngVm.IsCurrentView && !pngVm.IsFullMap);
        var colorVm = (BinColorDialogViewModel)color.DataContext;
        ((TextBox)color.FindName("ColorTextBox")).Text = "#ABCDEF";
        Assert.That(colorVm.PreviewColorHex == "#ABCDEF");
        png.Close(); color.Close();
    }
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
    private sealed class BindingErrors : TraceListener
    {
        public List<string> Messages { get; } = new();
        public override void Write(string? message) { if (!string.IsNullOrEmpty(message)) Messages.Add(message); }
        public override void WriteLine(string? message) => Write(message);
    }
    [Case("Window")]
    public static async Task RealWindowBindingsAndCloseCancellation()
    {
        using var f = new Fixture(); var dialogs = new Dialogs();
        var window = new Main.MainWindow(f.Session, dialogs) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        window.Show(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var vm = (MainWindowViewModel)window.DataContext;
        Assert.That(!((Button)window.FindName("ExportCsvButton")).IsEnabled);
        File.WriteAllText(f.File("map.txt"), "X:2\nY:1\n$ K\n");
        await window.LoadFileAsync(f.File("map.txt"));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.That(((Button)window.FindName("ExportCsvButton")).IsEnabled);
        Assert.That(((TextBlock)window.FindName("EmptyStateText")).Visibility == Visibility.Collapsed);
        f.Session.SetSelection(new[] { 0 }); vm.Editing.NewBinText = "Z"; vm.Editing.ApplyCommand.Execute(null);
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Cancel); window.Close();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); Assert.That(window.IsVisible);
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Discard); window.Close();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); Assert.That(!window.IsVisible);
    }
}
