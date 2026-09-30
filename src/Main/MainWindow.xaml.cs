using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Main.Presentation;
using Main.Services;
using Main.ViewModels;
using WaferMap.Abstractions;
using WaferMap.ViewModels;
namespace Main;
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly WaferMapPresenter _presenter;
    private readonly DispatcherTimer _sidePanelHideTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _allowClose;
    private bool _closingPending;
    internal MainWindow(IWaferMapSession session, IUserDialogService dialogs)
    {
        InitializeComponent();
        _presenter = new(MapControl);
        _viewModel = new(session, dialogs, new WpfEditCommitter(RulesGrid), _presenter, new());
        DataContext = _viewModel;
        _viewModel.PropertyChanged += OnSidePanelModeChanged;
        MapControl.Cursor = Cursors.SizeAll;
        _sidePanelHideTimer.Tick += OnSidePanelHideTimerTick;
        Closing += OnClosing;
        Closed += OnClosed;
    }
    public Task LoadFileAsync(string path) => _viewModel.OpenFileAsync(path);
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        if (_closingPending) return;
        _closingPending = true;
        try
        {
            if (await _viewModel.RequestCloseAsync())
            {
                _allowClose = true;
                _ = Dispatcher.BeginInvoke(new Action(Close));
            }
        }
        finally { _closingPending = false; }
    }
    private void OnClosed(object? sender, EventArgs e)
    {
        _sidePanelHideTimer.Stop();
        _sidePanelHideTimer.Tick -= OnSidePanelHideTimerTick;
        Closing -= OnClosing;
        Closed -= OnClosed;
        _viewModel.PropertyChanged -= OnSidePanelModeChanged;
        _viewModel.Dispose();
        _presenter.Dispose();
    }
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_viewModel.IsInteractionEnabled) { e.Handled = true; return; }
        ICommand? command = null;
        if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) != 0) command = _viewModel.OpenCommand;
        else if (e.Key == Key.R && (Keyboard.Modifiers & ModifierKeys.Control) != 0) command = _viewModel.FitCommand;
        else if (e.Key == Key.Escape) command = _viewModel.ClearCommand;
        else if (Keyboard.FocusedElement is not TextBox && Keyboard.Modifiers == ModifierKeys.None)
            command = e.Key switch { Key.F => _viewModel.FitCommand, Key.R => _viewModel.RotateCommand, _ => null };
        if (command is null) return;
        if (command.CanExecute(null)) command.Execute(null);
        e.Handled = true;
    }
    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (TryGetFirstTextFile(e.Data, out var path)) { e.Handled = true; await LoadFileAsync(path); }
    }
    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = _viewModel.OpenCommand.CanExecute(null) && TryGetFirstTextFile(e.Data, out _)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }
    private static bool TryGetFirstTextFile(IDataObject data, out string path)
    {
        path = data.GetData(DataFormats.FileDrop) is string[] files
            ? files.FirstOrDefault(file => string.Equals(Path.GetExtension(file), ".txt", StringComparison.OrdinalIgnoreCase)) ?? ""
            : "";
        return path.Length > 0;
    }
    private void OnLegendPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (GetLegendItemAtMouse(e) is { } item) _viewModel.Configuration.ToggleVisibilityCommand.Execute(item.Symbol);
    }
    private void OnLegendMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (GetLegendItemAtMouse(e) is { } item) _viewModel.Search.ToggleHighlightCommand.Execute(item.Symbol);
    }
    private LegendItemViewModel? GetLegendItemAtMouse(MouseButtonEventArgs e)
        => e.OriginalSource is DependencyObject source &&
           ItemsControl.ContainerFromElement(LegendList, source) is ListBoxItem { DataContext: LegendItemViewModel item }
            ? item : null;
    private void OnSidePanelToggleClick(object sender, RoutedEventArgs e)
    {
        if (SidePanelToggleButton.IsChecked == true) OpenSidePanel(); else CloseSidePanel();
    }
    private void OnSidePanelCloseClick(object sender, RoutedEventArgs e) => CloseSidePanel();
    private void OnSidePanelModeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.IsSidePanelPinned)) return;
        _sidePanelHideTimer.Stop();
        if (_viewModel.IsSidePanelPinned) OpenSidePanel();
        else if (SidePanelRegion.Visibility == Visibility.Visible && !SidePanelRegion.IsMouseOver && !_viewModel.IsSimulationActive)
            _sidePanelHideTimer.Start();
    }
    private void OnSidePanelMouseEnter(object sender, MouseEventArgs e) => _sidePanelHideTimer.Stop();
    private void OnSidePanelMouseLeave(object sender, MouseEventArgs e)
    {
        _sidePanelHideTimer.Stop();
        // 模拟控制位于面板内，运行或暂停时保持面板可见以便立即结束。
        if (SidePanelRegion.Visibility == Visibility.Visible && !_viewModel.IsSidePanelPinned && !_viewModel.IsSimulationActive) _sidePanelHideTimer.Start();
    }
    private void OnSidePanelHideTimerTick(object? sender, EventArgs e)
    {
        // 固定模式和模拟期间都不自动收起，保持操作入口可用。
        if (_viewModel.IsSidePanelPinned || _viewModel.IsSimulationActive) { _sidePanelHideTimer.Stop(); return; }
        _sidePanelHideTimer.Stop();
        if (!SidePanelRegion.IsMouseOver) CloseSidePanel();
    }
    private void OpenSidePanel()
    {
        _sidePanelHideTimer.Stop();
        SidePanelToggleButton.IsChecked = true;
        SidePanelRegion.Visibility = Visibility.Visible;
        SidePanelToggleButton.Visibility = Visibility.Collapsed;
    }
    private void CloseSidePanel()
    {
        _sidePanelHideTimer.Stop();
        SidePanelToggleButton.IsChecked = false;
        SidePanelRegion.Visibility = Visibility.Collapsed;
        SidePanelToggleButton.Visibility = Visibility.Visible;
    }
}
