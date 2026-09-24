using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Main.Services;
using WaferMap.Abstractions;
using WaferMap.Models;
using WaferMap.ViewModels;

namespace Main;

public partial class MainWindow : Window
{
    private sealed record BinChoice(string Symbol, string DisplayText);

    private readonly IWaferMapSession _session = new WaferMapSession();
    private IReadOnlyList<BinRuleViewModel> _subscribedRuleRows = Array.Empty<BinRuleViewModel>();
    private IReadOnlyList<int> _searchMatches = Array.Empty<int>();
    private int _currentSearchMatchIndex = -1;
    private bool _isRebindingRules;
    private bool _isApplyingDisplayOptions = true;
    private bool _isSwitchingProfile;
    private readonly DispatcherTimer _sidePanelHideTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private Window? _hostWindow;
    private bool _allowClose;
    private bool _isSaving;
    private bool _isLoading;
    private bool _isPromptingLoad;
    private bool _useRecalculatedHeaderStatistics;
    private readonly BackgroundExportOperation _exportOperation = new();

    private bool IsBusy => _isSaving || _isLoading || _exportOperation.IsRunning;

    public MainWindow()
    {
        _isApplyingDisplayOptions = true;
        InitializeComponent();
        _exportOperation.StateChanged += OnExportStateChanged;
        _sidePanelHideTimer.Tick += OnSidePanelHideTimerTick;
        Unloaded += OnSidePanelUnloaded;

        ((DataGridComboBoxColumn)RulesGrid.Columns[1]).ItemsSource = Enum.GetValues<BinCategory>();
        RulesGrid.ItemsSource = _session.RuleRows;
        LegendList.ItemsSource = _session.LegendItems;
        SubscribeToRuleRows(_session.RuleRows);

        RefreshBinEditChoices();

        MapControl.Cursor = Cursors.SizeAll;
        MapControl.ViewportChanged += OnMapViewportChanged;
        MapControl.CellHovered += OnMapCellHovered;
        MapControl.SelectionChanged += OnMapSelectionChanged;
        MapControl.CategoryVisibility = _session.CategoryVisibility;
        MapControl.ActiveProfileName = _session.ActiveProfileName;

        BindProfileControls();
        ApplyActiveDisplayOptions();
        ApplyCategoryVisibilityControls();
        _isApplyingDisplayOptions = false;

        UpdateSummary();
        UpdateViewportStatus();
        UpdateSelectionStatisticsText();
        UpdateSearchNavigationState();
        UpdateSaveState();
    }

    private void OnSidePanelToggleClick(object sender, RoutedEventArgs e)
    {
        if (SidePanelToggleButton.IsChecked == true)
        {
            OpenSidePanel();
        }
        else
        {
            CloseSidePanel();
        }
    }

    private void OnSidePanelCloseClick(object sender, RoutedEventArgs e)
        => CloseSidePanel();

    private void OnSidePanelMouseEnter(object sender, MouseEventArgs e)
        => _sidePanelHideTimer.Stop();

    private void OnSidePanelMouseLeave(object sender, MouseEventArgs e)
    {
        _sidePanelHideTimer.Stop();
        if (SidePanelRegion.Visibility == Visibility.Visible)
        {
            _sidePanelHideTimer.Start();
        }
    }

    private void OnSidePanelHideTimerTick(object? sender, EventArgs e)
    {
        _sidePanelHideTimer.Stop();
        if (!SidePanelRegion.IsMouseOver)
        {
            CloseSidePanel();
        }
    }

    private void OnSidePanelUnloaded(object sender, RoutedEventArgs e)
        => _sidePanelHideTimer.Stop();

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
