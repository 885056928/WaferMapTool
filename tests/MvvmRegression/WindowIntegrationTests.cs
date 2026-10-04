using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Diagnostics;
using Main.ViewModels;
namespace MvvmRegression;
internal static class WindowIntegrationTests
{
    [Case("Selection")]
    public static async Task RealControlMergesSelectionsAndInvertButtonUpdatesTheSameIndices()
    {
        using var f = new Fixture(); await f.Load("X:4\nY:1\n$ K $ K\n");
        var window = new Main.MainWindow(f.Session, new Dialogs()) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        try
        {
            window.Show();
            ((FrameworkElement)window.FindName("SidePanelRegion")).Visibility = Visibility.Visible;
            var tabs = (TabControl)window.FindName("DetailsTabControl");
            tabs.SelectedItem = tabs.Items.Cast<TabItem>().Single(tab => (string)tab.Header == "选区");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var control = (WaferMap.Controls.WaferMapControl)window.FindName("MapControl");
            var apply = control.GetType().GetMethod("ApplySelection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            apply.Invoke(control, new object[] { new[] { 0 }, false, false });
            apply.Invoke(control, new object[] { new[] { 2 }, true, false });
            apply.Invoke(control, new object[] { new[] { 1,2 }, true, false });
            Assert.That(control.SelectedIndices.SetEquals(new[] { 0,1,2 }) && f.Session.SelectedIndices.SequenceEqual(new[] { 0,1,2 }));
            apply.Invoke(control, new object[] { new[] { 0 }, true, true });
            Assert.That(control.SelectedIndices.SetEquals(new[] { 1,2 }));
            var button = (Button)window.FindName("InvertSelectionButton");
            Assert.That(button.IsEnabled); button.Command.Execute(null);
            Assert.That(control.SelectedIndices.SetEquals(new[] { 0,3 }) && f.Session.SelectedIndices.SequenceEqual(new[] { 0,3 }));
            var vm = (MainWindowViewModel)window.DataContext;
            vm.Picking.StartCommand.Execute(null); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.That(!button.IsEnabled);
            vm.Picking.EndCommand.Execute(null);
        }
        finally { window.Close(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); }
    }

    [Case("Window")]
    public static async Task SettingsPinTogglesIconAndPreventsAutomaticHiding()
    {
        using var f = new Fixture();
        var window = new Main.MainWindow(f.Session, new Dialogs()) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        try
        {
            window.Show(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var vm = (MainWindowViewModel)window.DataContext;
            var button = (Button)window.FindName("SidePanelPinButton");
            var panel = (FrameworkElement)window.FindName("SidePanelRegion");
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var tick = typeof(Main.MainWindow).GetMethod("OnSidePanelHideTimerTick", flags)!;
            var icon = (System.Windows.Shapes.Path)button.Content;
            var pinGeometry = icon.Data;
            Assert.That(!vm.IsSidePanelPinned && (string)button.ToolTip == "固定显示");
            button.Command.Execute(null); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.That(vm.IsSidePanelPinned && panel.Visibility == Visibility.Visible && (string)button.ToolTip == "自动隐藏");
            Assert.That(!ReferenceEquals(pinGeometry, icon.Data), "固定后应显示自动隐藏图标");
            tick.Invoke(window, new object?[] { null, EventArgs.Empty });
            Assert.That(panel.Visibility == Visibility.Visible, "固定显示不能被自动隐藏回调收起");
            button.Command.Execute(null); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.That(!vm.IsSidePanelPinned && (string)button.ToolTip == "固定显示");
            Assert.That(ReferenceEquals(pinGeometry, icon.Data), "恢复自动隐藏后应显示固定显示图标");
            tick.Invoke(window, new object?[] { null, EventArgs.Empty });
            Assert.That(panel.Visibility == Visibility.Collapsed);
        }
        finally { window.Close(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); }
    }

    [Case("Picking")]
    public static async Task PickingBindingsKeepPauseAndEndEnabledInRealWindow()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:2\n$ K $\n$ $ K\n");
        var window = new Main.MainWindow(f.Session, new Dialogs()) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        var trace = new BindingErrors();
        PresentationTraceSources.DataBindingSource.Listeners.Add(trace);
        var oldLevel = PresentationTraceSources.DataBindingSource.Switch.Level;
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        try
        {
            window.Show();
            ((FrameworkElement)window.FindName("SidePanelRegion")).Visibility = Visibility.Visible;
            var tabs = (TabControl)window.FindName("DetailsTabControl");
            tabs.SelectedItem = tabs.Items.Cast<TabItem>().Single(tab => (string)tab.Header == "模拟挑料");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var vm = (MainWindowViewModel)window.DataContext;
            vm.RotateCommand.Execute(null);
            Assert.That(vm.Picking.FirstCellText.Contains("原始 X: 0  Y: 1"), "真实窗口旋转后起点应采用显示左上");
            vm.Configuration.InvertX = true;
            Assert.That(vm.Picking.FirstCellText.Contains("原始 X: 0  Y: 0"), "镜像后预览应立即更新");
            ((TextBox)window.FindName("PickingIntervalBox")).Text = "10000";
            var start = (Button)window.FindName("StartPickingButton");
            Assert.That(start.IsEnabled && vm.Picking.IntervalText == "10000");
            start.Command.Execute(null);
            vm.Picking.Advance(); vm.Picking.PauseCommand.Execute(null);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.That(((Grid)window.Content).IsEnabled && !start.IsEnabled);
            Assert.That(((Button)window.FindName("ResumePickingButton")).IsEnabled && ((Button)window.FindName("EndPickingButton")).IsEnabled);
            Assert.That(!((Button)window.FindName("ResetPickingButton")).IsEnabled, "暂停期间不能重置本轮");
            Assert.That(!((ComboBox)window.FindName("PickingAxisBox")).IsEnabled && !((TextBox)window.FindName("SearchBox")).IsEnabled);
            Assert.That(!((DataGrid)window.FindName("RulesGrid")).IsEnabled && !((CheckBox)window.FindName("ShowGridCheckBox")).IsEnabled,
                "模拟期间规则和显示输入必须锁定，不能只禁用命令按钮");
            Assert.That(((TextBlock)window.FindName("PickingStatusText")).Text == "已暂停");
            window.Close(); Assert.That(window.IsVisible && vm.Picking.IsActive);
            if (Environment.GetEnvironmentVariable("WAFERMAP_PICKING_PREVIEW") is { Length: > 0 } preview)
            {
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(window);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream = File.Create(preview); encoder.Save(stream);
            }
            Assert.That(trace.Messages.Count == 0, string.Join(Environment.NewLine, trace.Messages));
            vm.Picking.EndCommand.Execute(null);
            var reset = (Button)window.FindName("ResetPickingButton");
            Assert.That(reset.IsEnabled);
            reset.Command.Execute(null);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.That(vm.Picking.PickedCount == 0 && ((TextBlock)window.FindName("PickingStatusText")).Text == "待开始");
        }
        finally
        {
            ((MainWindowViewModel)window.DataContext).Picking.EndCommand.Execute(null);
            window.Close(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            PresentationTraceSources.DataBindingSource.Listeners.Remove(trace);
            PresentationTraceSources.DataBindingSource.Switch.Level = oldLevel;
        }
    }

    [Case("Picking")]
    public static async Task TwentyMillisecondCenteringRunsInRealWindow()
    {
        using var f = new Fixture();
        await f.Load("X:80\nY:60\n" + string.Join("\n", Enumerable.Repeat(string.Join(" ", Enumerable.Repeat("$", 80)), 60)) + "\n");
        var window = new Main.MainWindow(f.Session, new Dialogs()) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        try
        {
            window.Show(); ((FrameworkElement)window.FindName("SidePanelRegion")).Visibility = Visibility.Visible;
            ((TabControl)window.FindName("DetailsTabControl")).SelectedItem = ((TabControl)window.FindName("DetailsTabControl")).Items.Cast<TabItem>().Single(tab => (string)tab.Header == "模拟挑料");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var vm = (MainWindowViewModel)window.DataContext;
            var follow = (CheckBox)window.FindName("PickingAutoCenterCheckBox");
            Assert.That(follow.IsChecked == true);
            vm.Picking.IntervalText = "20";
            var sampled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            vm.Picking.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.Picking.PickedCount) && vm.Picking.PickedCount >= 50) sampled.TrySetResult(); };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            vm.Picking.StartCommand.Execute(null);
            Assert.That(follow.IsEnabled);
            await sampled.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Console.WriteLine($"20ms native window: {vm.Picking.PickedCount} cells / {clock.Elapsed.TotalMilliseconds:F0} ms");
            vm.Picking.PauseCommand.Execute(null); follow.IsChecked = false;
            Assert.That(!vm.Picking.AutoCenter && follow.IsEnabled);
            vm.Picking.EndCommand.Execute(null);
        }
        finally
        {
            ((MainWindowViewModel)window.DataContext).Picking.EndCommand.Execute(null);
            window.Close(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
    }

    [Case("Path")]
    public static async Task PathWindowButtonsBindingsOverlayAndReset()
    {
        using var f = new Fixture(); await f.Load("X:7\nY:5\n$ $ $ $ $ $ $\n$ . . . . . $\n$ $ $ . $ $ $\n$ . $ . $ . $\n$ $ $ $ $ $ $\n");
        var trace = new BindingErrors(); var oldLevel = PresentationTraceSources.DataBindingSource.Switch.Level;
        PresentationTraceSources.DataBindingSource.Listeners.Add(trace);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        var window = new Main.MainWindow(f.Session, new Dialogs()) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        try
        {
            window.Show(); ((FrameworkElement)window.FindName("SidePanelRegion")).Visibility = Visibility.Visible;
            var tabs = (TabControl)window.FindName("DetailsTabControl");
            tabs.SelectedItem = tabs.Items.Cast<TabItem>().Single(tab => (string)tab.Header == "模拟路径");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var vm = (MainWindowViewModel)window.DataContext;
            var control = (WaferMap.Controls.WaferMapControl)window.FindName("MapControl");
            var apply = control.GetType().GetMethod("ApplySelection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            apply.Invoke(control, new object[] { new[] { 0 }, false, false });
            var a = (Button)window.FindName("SetPathAButton"); Assert.That(a.IsEnabled); a.Command.Execute(null);
            apply.Invoke(control, new object[] { new[] { 34 }, false, false });
            var b = (Button)window.FindName("SetPathBButton"); Assert.That(b.IsEnabled); b.Command.Execute(null);
            var interval = (TextBox)window.FindName("PathIntervalBox"); interval.Text = "10000";
            var plan = (Button)window.FindName("PlanPathButton"); Assert.That(plan.IsEnabled);
            await ((Main.Infrastructure.AsyncRelayCommand)plan.Command).ExecuteAsync();
            Assert.That(vm.PathSimulation.TotalSteps > 0 && vm.PathSimulation.StatusText == "已规划");
            vm.RotateCommand.Execute(null); vm.Configuration.InvertX = true;
            Assert.That(vm.PathSimulation.TotalSteps > 0 && vm.PathSimulation.AIndex == 0);
            await ((Main.Infrastructure.AsyncRelayCommand)((Button)window.FindName("StartPathButton")).Command).ExecuteAsync();
            vm.PathSimulation.Advance(); vm.PathSimulation.Advance();
            ((Button)window.FindName("PausePathButton")).Command.Execute(null);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.That(!a.IsEnabled && !b.IsEnabled && !interval.IsEnabled && !plan.IsEnabled);
            Assert.That(((Button)window.FindName("ResumePathButton")).IsEnabled && ((Button)window.FindName("EndPathButton")).IsEnabled);
            var follow = (CheckBox)window.FindName("PathAutoCenterCheckBox"); Assert.That(follow.IsChecked == true && follow.IsEnabled);
            follow.IsChecked = false; Assert.That(!vm.PathSimulation.AutoCenter);
            Assert.That(((TextBlock)window.FindName("PathStatusText")).Text == "已暂停");
            window.Close(); Assert.That(window.IsVisible && vm.PathSimulation.IsActive);
            if (Environment.GetEnvironmentVariable("WAFERMAP_PATH_PREVIEW") is { Length: > 0 } preview)
            {
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(window); var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream = File.Create(preview); encoder.Save(stream);
            }
            vm.PathSimulation.EndCommand.Execute(null);
            ((Button)window.FindName("ResetPathButton")).Command.Execute(null);
            Assert.That(vm.PathSimulation.CompletedSteps == 0 && vm.PathSimulation.AIndex == 0 && vm.PathSimulation.BIndex == 34);
            Assert.That(trace.Messages.Count == 0, string.Join(Environment.NewLine, trace.Messages));
        }
        finally
        {
            ((MainWindowViewModel)window.DataContext).PathSimulation.EndCommand.Execute(null);
            window.Close(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            PresentationTraceSources.DataBindingSource.Listeners.Remove(trace);
            PresentationTraceSources.DataBindingSource.Switch.Level = oldLevel;
        }
    }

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
