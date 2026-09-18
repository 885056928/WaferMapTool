using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Main.Views;
using Microsoft.Win32;
using WaferMap.Abstractions;
using WaferMap.Configuration;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Services;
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

    private bool IsBusy => _isSaving || _isLoading;

    public MainWindow()
    {
        _isApplyingDisplayOptions = true;
        InitializeComponent();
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

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
        {
            return;
        }

        _hostWindow = this;
        Closing += OnHostWindowClosing;

        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            await LoadFileWithPromptAsync(args[1]);
        }
    }

    public Task LoadFileAsync(string path) => LoadFileWithPromptAsync(path);

    private async Task LoadFileWithPromptAsync(string path)
    {
        if (IsBusy || _isPromptingLoad)
        {
            return;
        }

        _isPromptingLoad = true;
        try
        {
            if (!await ConfirmContinueWithUnsavedChangesAsync())
            {
                return;
            }

            await LoadFileCoreAsync(path);
        }
        finally
        {
            _isPromptingLoad = false;
        }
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

    private async void OnOpenClick(object sender, RoutedEventArgs e)
        => await ShowOpenFileDialogAsync();

    private async Task ShowOpenFileDialogAsync()
    {
        if (IsBusy || _isPromptingLoad)
        {
            return;
        }

        _isPromptingLoad = true;
        try
        {
            if (!await ConfirmContinueWithUnsavedChangesAsync())
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Filter = "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            {
                await LoadFileCoreAsync(dialog.FileName);
            }
        }
        finally
        {
            _isPromptingLoad = false;
        }
    }

    private async Task LoadFileCoreAsync(string path)
    {
        if (IsBusy)
        {
            return;
        }

        _isLoading = true;
        IsEnabled = false;
        UpdateSaveState();
        try
        {
            try
            {
                await _session.LoadFileAsync(path);
            }
            catch (WaferMapParseException exception)
            {
                ShowFileError(exception.Message);
                return;
            }
            catch (IOException exception)
            {
                ShowFileError(exception.Message);
                return;
            }
            catch (UnauthorizedAccessException exception)
            {
                ShowFileError(exception.Message);
                return;
            }

            _useRecalculatedHeaderStatistics = false;
            MapControl.Document = _session.CurrentDocument;
            MapControl.Rules = _session.CurrentRules;
            MapControl.CategoryVisibility = _session.CategoryVisibility;
            MapControl.ActiveProfileName = _session.ActiveProfileName;
            MapControl.SelectedIndices = new HashSet<int>();
            MapControl.SearchMatches = new HashSet<int>();
            MapControl.HighlightedSymbol = null;
            _searchMatches = Array.Empty<int>();
            _currentSearchMatchIndex = -1;
            SearchBox.Clear();
            _session.SetSelection(Array.Empty<int>());
            UpdateBinEditState();
            SelectionStatusText.Text = "Selection: 0";

            BindSessionCollections();
            RefreshBinEditChoices();
            BindProfileControls();
            ApplyActiveDisplayOptions();
            EmptyStateText.Visibility = Visibility.Collapsed;
            UpdateSummary();
            UpdateSelectionStatisticsText();
            UpdateViewportStatus();
            UpdateSearchNavigationState();
            MapControl.RequestRender();
        }
        finally
        {
            IsEnabled = true;
            _isLoading = false;
            UpdateSaveState();
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!TryGetFirstTextFile(e.Data, out var path))
        {
            return;
        }

        e.Handled = true;
        await LoadFileWithPromptAsync(path);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = TryGetFirstTextFile(e.Data, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private static bool TryGetFirstTextFile(IDataObject data, out string path)
    {
        path = string.Empty;
        if (!data.GetDataPresent(DataFormats.FileDrop) ||
            data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return false;
        }

        path = files.FirstOrDefault(file =>
            string.Equals(Path.GetExtension(file), ".txt", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        return path.Length > 0;
    }

    private void ShowFileError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "打开文件失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    private void UpdateSaveState()
    {
        SaveMapButton.IsEnabled = !IsBusy && _session.CanSave;
        DirtyStateText.Text = _session.CurrentDocument is null
            ? "未打开文件"
            : _session.IsDirty ? "已修改，未保存" : "已保存";
    }

    private async Task<bool> TrySaveMapAsync()
    {
        if (IsBusy || !_session.CanSave)
        {
            return false;
        }

        var originalName = _session.CurrentFilePath is null
            ? "wafermap_modified.txt"
            : Path.GetFileNameWithoutExtension(_session.CurrentFilePath) + "_modified.txt";
        var dialog = new SaveFileDialog
        {
            Filter = "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*",
            FileName = originalName,
            AddExtension = true,
            DefaultExt = ".txt"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return false;
        }

        _isSaving = true;
        UpdateSaveState();
        IsEnabled = false;

        try
        {
            await _session.SaveModifiedAsync(dialog.FileName);
            if (_session.CurrentDocument?.Format == WaferMapFormat.Classic)
            {
                _useRecalculatedHeaderStatistics = true;
            }
        }
        catch (Exception exception) when (IsExportException(exception))
        {
            ShowSaveError(exception.Message);
            return false;
        }
        finally
        {
            IsEnabled = true;
            _isSaving = false;
            UpdateSaveState();
        }

        UpdateSummary();
        return true;
    }

    private async void OnSaveMapClick(object sender, RoutedEventArgs e)
        => await TrySaveMapAsync();

    private async Task<bool> ConfirmContinueWithUnsavedChangesAsync()
    {
        if (IsBusy)
        {
            return false;
        }

        if (!_session.IsDirty)
        {
            return true;
        }

        var result = MessageBox.Show(
            Window.GetWindow(this),
            "当前 WaferMap 已修改但尚未保存。是否先保存？",
            "未保存的修改",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        return result switch
        {
            MessageBoxResult.Yes => await TrySaveMapAsync(),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private async void OnHostWindowClosing(
        object? sender,
        System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        if (IsBusy)
        {
            e.Cancel = true;
            return;
        }

        if (!_session.IsDirty)
        {
            return;
        }

        e.Cancel = true;
        if (!await ConfirmContinueWithUnsavedChangesAsync())
        {
            return;
        }

        var hostWindow = _hostWindow;
        if (hostWindow is null)
        {
            return;
        }

        _allowClose = true;
        _ = hostWindow.Dispatcher.BeginInvoke(
            DispatcherPriority.Normal,
            new Action(hostWindow.Close));
    }

    private void ShowSaveError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "保存失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    private void OnFitClick(object sender, RoutedEventArgs e)
    {
        MapControl.FitToView();
        UpdateViewportStatus();
    }

    private void OnRotateClick(object sender, RoutedEventArgs e)
    {
        MapControl.RotateClockwise();
        UpdateViewportStatus();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            e.Handled = true;
            _ = ShowOpenFileDialogAsync();
            return;
        }

        if (e.Key == Key.R && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            MapControl.FitToView();
            UpdateViewportStatus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            ClearSelectionAndSearch();
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is TextBox || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F when MapControl.Document is not null:
                MapControl.FitToView();
                UpdateViewportStatus();
                e.Handled = true;
                break;
            case Key.R when MapControl.Document is not null:
                MapControl.RotateClockwise();
                UpdateViewportStatus();
                e.Handled = true;
                break;
        }
    }

    private void OnSearchClick(object sender, RoutedEventArgs e)
        => ExecuteSearch();

    private void OnPreviousMatchClick(object sender, RoutedEventArgs e)
        => NavigateSearch(-1);

    private void OnNextMatchClick(object sender, RoutedEventArgs e)
        => NavigateSearch(1);

    private void ExecuteSearch()
    {
        if (MapControl.Document is null)
        {
            ClearSearch();
            return;
        }

        _searchMatches = WaferMapSearchService.Search(
            MapControl.Document,
            MapControl.Rules,
            SearchBox.Text);
        _currentSearchMatchIndex = _searchMatches.Count > 0 ? 0 : -1;
        MapControl.SearchMatches = _searchMatches.ToHashSet();
        UpdateSearchNavigationState();

        if (_searchMatches.Count > 0)
        {
            MapControl.CenterOnCell(_searchMatches[0]);
        }
    }

    private void NavigateSearch(int offset)
    {
        if (_searchMatches.Count == 0)
        {
            return;
        }

        if (_currentSearchMatchIndex < 0 || _currentSearchMatchIndex >= _searchMatches.Count)
        {
            _currentSearchMatchIndex = 0;
        }
        else
        {
            _currentSearchMatchIndex =
                (_currentSearchMatchIndex + offset + _searchMatches.Count) % _searchMatches.Count;
        }

        MapControl.CenterOnCell(_searchMatches[_currentSearchMatchIndex]);
    }

    private void ClearSelectionAndSearch()
    {
        MapControl.SelectedIndices = new HashSet<int>();
        _session.SetSelection(Array.Empty<int>());
        UpdateBinEditState();
        SelectionStatusText.Text = "Selection: 0";
        UpdateSelectionStatisticsText();
        ClearSearch();
        MapControl.RequestRender();
    }

    private void ClearSearch()
    {
        _searchMatches = Array.Empty<int>();
        _currentSearchMatchIndex = -1;
        MapControl.SearchMatches = new HashSet<int>();
        SearchBox.Clear();
        UpdateSearchNavigationState();
    }

    private void UpdateSearchNavigationState()
    {
        var hasDocument = MapControl.Document is not null;
        SearchBox.IsEnabled = hasDocument;
        SearchButton.IsEnabled = hasDocument;
        ExportPngButton.IsEnabled = hasDocument;
        ExportCsvButton.IsEnabled = hasDocument;
        PrintButton.IsEnabled = hasDocument;

        var canNavigate = _searchMatches.Count > 0;
        PreviousMatchButton.IsEnabled = canNavigate;
        NextMatchButton.IsEnabled = canNavigate;
    }

    private void BindProfileControls()
    {
        _isSwitchingProfile = true;
        try
        {
            ProfileSelector.ItemsSource = _session.ProfileNames;
            ProfileSelector.SelectedItem = _session.ActiveProfileName;
            ProfileNameBox.Text = _session.ActiveProfileName;
        }
        finally
        {
            _isSwitchingProfile = false;
        }
    }

    private void ApplyActiveDisplayOptions()
    {
        var options = _session.ActiveDisplayOptions;
        var wasApplying = _isApplyingDisplayOptions;
        _isApplyingDisplayOptions = true;
        try
        {
            ShowGridCheckBox.IsChecked = options.ShowGrid;
            ShowCoordinatesCheckBox.IsChecked = options.ShowCoordinates;
            ShowFlatCheckBox.IsChecked = options.ShowFlat;
            ShowNoDieCellsCheckBox.IsChecked = options.ShowNoDieCells;
            CellGapBox.Text = options.CellGap.ToString("0.###", CultureInfo.InvariantCulture);
            InvertXCheckBox.IsChecked = options.InvertX;
            InvertYCheckBox.IsChecked = options.InvertY;
        }
        finally
        {
            _isApplyingDisplayOptions = wasApplying;
        }

        MapControl.ActiveProfileName = _session.ActiveProfileName;
        MapControl.ApplyDisplayOptions(options);
    }

    private void ApplyCategoryVisibilityControls()
    {
        var wasApplying = _isApplyingDisplayOptions;
        _isApplyingDisplayOptions = true;
        try
        {
            NoDieCategoryCheckBox.IsChecked = _session.CategoryVisibility.NoDie;
            PassCategoryCheckBox.IsChecked = _session.CategoryVisibility.Pass;
            FailCategoryCheckBox.IsChecked = _session.CategoryVisibility.Fail;
            CustomCategoryCheckBox.IsChecked = _session.CategoryVisibility.Custom;
        }
        finally
        {
            _isApplyingDisplayOptions = wasApplying;
        }
    }

    private void OnProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSwitchingProfile || ProfileSelector.SelectedItem is not string profileName)
        {
            return;
        }

        if (string.Equals(profileName, _session.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SwitchActiveProfile(profileName);
    }

    private void OnNewProfileClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_session.CreateProfile(ProfileNameBox.Text))
            {
                _useRecalculatedHeaderStatistics = false;
            }
            RefreshAfterProfileChange();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            BindProfileControls();
        }
    }

    private void OnRenameProfileClick(object sender, RoutedEventArgs e)
    {
        try
        {
            _session.RenameActiveProfile(ProfileNameBox.Text);
            RefreshAfterProfileChange();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            BindProfileControls();
        }
    }

    private void OnDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            Window.GetWindow(this),
            $"确定删除配置方案“{_session.ActiveProfileName}”吗？",
            "删除配置方案",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            if (_session.DeleteActiveProfile())
            {
                _useRecalculatedHeaderStatistics = false;
            }
            RefreshAfterProfileChange();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            BindProfileControls();
        }
    }

    private void SwitchActiveProfile(string profileName)
    {
        try
        {
            if (_session.SwitchProfile(profileName))
            {
                _useRecalculatedHeaderStatistics = false;
            }
            RefreshAfterProfileChange();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            BindProfileControls();
        }
    }

    private void RefreshAfterProfileChange()
    {
        _isRebindingRules = true;
        try
        {
            MapControl.Rules = _session.CurrentRules;
            MapControl.CategoryVisibility = _session.CategoryVisibility;
            MapControl.ActiveProfileName = _session.ActiveProfileName;
            MapControl.SelectedIndices = _session.SelectedIndices.ToHashSet();
            BindSessionCollections();
            RefreshBinEditChoices();
            BindProfileControls();
            ApplyActiveDisplayOptions();
            ApplyCategoryVisibilityControls();
            UpdateSummary();
            UpdateSelectionStatisticsText();
            SelectionStatusText.Text = $"Selection: {_session.SelectedIndices.Count}";
            UpdateSaveState();
        }
        finally
        {
            _isRebindingRules = false;
        }
    }

    private void OnDisplayOptionChanged(object sender, EventArgs e)
    {
        if (_isApplyingDisplayOptions)
        {
            return;
        }

        var options = _session.ActiveDisplayOptions;
        options.ShowGrid = ShowGridCheckBox.IsChecked == true;
        options.ShowCoordinates = ShowCoordinatesCheckBox.IsChecked == true;
        options.ShowFlat = ShowFlatCheckBox.IsChecked == true;
        options.ShowNoDieCells = ShowNoDieCellsCheckBox.IsChecked == true;
        options.InvertX = InvertXCheckBox.IsChecked == true;
        options.InvertY = InvertYCheckBox.IsChecked == true;

        if (!TryParseCellGap(CellGapBox.Text, out var cellGap))
        {
            return;
        }

        options.CellGap = cellGap;
        _session.UpdateActiveDisplayOptions(options);
        MapControl.ApplyDisplayOptions(options);
    }

    private void OnCategoryVisibilityChanged(object sender, RoutedEventArgs e)
    {
        if (_isApplyingDisplayOptions || sender is not CheckBox checkBox)
        {
            return;
        }

        var isVisible = checkBox.IsChecked == true;
        var category = checkBox.Name switch
        {
            nameof(NoDieCategoryCheckBox) => BinCategory.NoDie,
            nameof(PassCategoryCheckBox) => BinCategory.Pass,
            nameof(FailCategoryCheckBox) => BinCategory.Fail,
            _ => BinCategory.Custom
        };

        _session.SetCategoryVisible(category, isVisible);
        MapControl.CategoryVisibility = _session.CategoryVisibility;
        LegendList.ItemsSource = _session.LegendItems;
        UpdateSummary();
        MapControl.RequestRender();
    }

    private static bool TryParseCellGap(string text, out double cellGap)
    {
        cellGap = 0;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed) &&
            !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
        {
            return false;
        }

        if (!double.IsFinite(parsed))
        {
            return false;
        }

        cellGap = Math.Clamp(parsed, 0, 0.95);
        return true;
    }
    private void OnLegendPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var item = GetLegendItemAtMouse(e);
        if (item is null)
        {
            return;
        }

        var rule = _session.RuleRows.FirstOrDefault(row =>
            string.Equals(row.Symbol, item.Symbol, StringComparison.Ordinal));
        if (rule is not null)
        {
            OnRuleValueChanged(rule);
        }
    }

    private void OnLegendMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var item = GetLegendItemAtMouse(e);
        if (item is null)
        {
            return;
        }

        MapControl.HighlightedSymbol = string.Equals(
            MapControl.HighlightedSymbol,
            item.Symbol,
            StringComparison.Ordinal)
            ? null
            : item.Symbol;
    }

    private LegendItemViewModel? GetLegendItemAtMouse(MouseButtonEventArgs e)
        => e.OriginalSource is DependencyObject source &&
           ItemsControl.ContainerFromElement(LegendList, source) is ListBoxItem
           {
               DataContext: LegendItemViewModel item
           }
            ? item
            : null;

    private void OnRuleValueChanged(BinRuleViewModel rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        rule.IsVisible = !rule.IsVisible;
    }

    private void OnMapViewportChanged(object? sender, EventArgs e)
        => UpdateViewportStatus();

    private void OnMapCellHovered(object? sender, WaferMap.Controls.CellHoveredEventArgs e)
    {
        CursorStatusText.Text = e.CellIndex is null
            ? "X: -  Y: -  Bin: -"
            : $"X: {e.X}  Y: {e.Y}  Display: {e.DisplayX},{e.DisplayY}  Bin: {e.Symbol}  {GetCategoryText(e.Category)}  {e.DisplayName}  统计: {(e.IncludeInStatistics ? "是" : "否")}  配置: {DisplayValue(e.ProfileName)}";
    }

    private void OnMapSelectionChanged(object? sender, WaferMap.Controls.SelectionChangedEventArgs e)
    {
        _session.SetSelection(e.CellIndices);
        UpdateBinEditState();
        MapControl.SelectedIndices = e.CellIndices.ToHashSet();
        SelectionStatusText.Text = $"Selection: {e.CellIndices.Count}";
        UpdateSelectionStatisticsText();
        MapControl.RequestRender();
    }

    private void OnRuleChanged(object? sender, EventArgs e)
    {
        if (_isRebindingRules)
        {
            return;
        }

        ApplyRuleChanges();
    }

    private void OnChooseColorClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not BinRuleViewModel rule)
        {
            return;
        }

        var dialog = new BinColorDialog(rule.ColorHex);
        if (Window.GetWindow(this) is { } owner)
        {
            dialog.Owner = owner;
        }

        if (dialog.ShowDialog() == true)
        {
            rule.ColorHex = dialog.SelectedColorHex;
        }
    }

    private void OnSaveRulesClick(object sender, RoutedEventArgs e)
    {
        try
        {
            CommitRuleEdits();
            ApplyRuleChanges();
            _session.SaveProfile();
            MessageBox.Show(
                Window.GetWindow(this),
                "规则已保存到应用配置。",
                "保存成功",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
        }
    }

    private void OnImportRulesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON profile (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            if (_session.ImportProfile(dialog.FileName))
            {
                _useRecalculatedHeaderStatistics = false;
            }
            RefreshAfterProfileChange();
            MessageBox.Show(
                Window.GetWindow(this),
                $"配置已导入并激活：{_session.ActiveProfileName}",
                "导入成功",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
        }
    }

    private void OnExportRulesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON profile (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "WaferMapProfile.json"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            CommitRuleEdits();
            ApplyRuleChanges();
            _session.ExportProfile(dialog.FileName);
            MessageBox.Show(
                Window.GetWindow(this),
                $"配置已导出到：\n{dialog.FileName}",
                "导出成功",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
        }
    }

    private void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        var document = MapControl.Document;
        if (document is null)
        {
            return;
        }

        try
        {
            CommitRuleEdits();
            ApplyRuleChanges();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = CreateExportFileName(".csv")
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            CsvExportService.Export(
                dialog.FileName,
                document,
                _session.CurrentRules,
                MapControl.Viewport.Rotation,
                MapControl.Viewport.InvertX,
                MapControl.Viewport.InvertY,
                _session.CategoryVisibility);
            ShowExportSuccess(dialog.FileName);
        }
        catch (Exception exception) when (IsExportException(exception))
        {
            ShowExportError(exception.Message);
        }
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (_session.CurrentDocument is not { } document)
        {
            return;
        }

        PrintPreviewWindow.ShowFor(
            document,
            _session.CurrentRules,
            MapControl.Viewport.Rotation,
            Window.GetWindow(this));
    }

    private void OnExportPngClick(object sender, RoutedEventArgs e)
    {
        var document = MapControl.Document;
        if (document is null)
        {
            return;
        }

        try
        {
            CommitRuleEdits();
            ApplyRuleChanges();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            return;
        }

        var saveDialog = new SaveFileDialog
        {
            Filter = "PNG (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true,
            FileName = CreateExportFileName(".png")
        };

        if (saveDialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        var optionsDialog = new PngExportOptionsDialog();
        if (Window.GetWindow(this) is { } owner)
        {
            optionsDialog.Owner = owner;
        }

        if (optionsDialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            PngExportService.Export(
                saveDialog.FileName,
                document,
                _session.CurrentRules,
                new PngExportOptions
                {
                    Mode = optionsDialog.ExportMode,
                    Rotation = MapControl.Viewport.Rotation,
                    Scale = optionsDialog.Scale,
                    IncludeStatistics = optionsDialog.IncludeStatistics,
                    IncludeLegend = optionsDialog.IncludeLegend,
                    ViewportZoom = MapControl.Viewport.Zoom,
                    ViewportCenterX = MapControl.Viewport.CenterX,
                    ViewportCenterY = MapControl.Viewport.CenterY,
                    LogicalViewportWidth = Math.Max(1, (int)Math.Round(MapControl.ActualWidth)),
                    LogicalViewportHeight = Math.Max(1, (int)Math.Round(MapControl.ActualHeight)),
                    RenderOptions = MapControl.RenderOptions
                });
            ShowExportSuccess(saveDialog.FileName);
        }
        catch (Exception exception) when (IsExportException(exception))
        {
            ShowExportError(exception.Message);
        }
    }

    private string CreateExportFileName(string extension)
    {
        var baseName = string.IsNullOrWhiteSpace(_session.CurrentFilePath)
            ? "WaferMap"
            : Path.GetFileNameWithoutExtension(_session.CurrentFilePath);
        return $"{baseName}_export{extension}";
    }

    private void ShowExportSuccess(string path)
        => MessageBox.Show(
            Window.GetWindow(this),
            $"已导出到：\n{path}",
            "导出成功",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

    private void ShowExportError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "导出失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    private static bool IsExportException(Exception exception)
        => exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException or
            OverflowException;

    private void OnResetRulesClick(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            Window.GetWindow(this),
            "恢复默认规则会清除当前规则配置，是否继续？",
            "恢复默认规则",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            if (_session.ResetRules())
            {
                _useRecalculatedHeaderStatistics = false;
            }
            RefreshAfterRuleSetChange();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
        }
    }

    private void ApplyRuleChanges()
    {
        _isRebindingRules = true;
        try
        {
            var serializationRulesChanged = _session.ApplyRuleChanges();
            if (serializationRulesChanged)
            {
                _useRecalculatedHeaderStatistics = false;
            }

            MapControl.Rules = _session.CurrentRules;
            BindSessionCollections();
            RefreshBinEditChoices();
            UpdateSummary();
            UpdateSelectionStatisticsText();
            MapControl.RequestRender();
            UpdateSaveState();
        }
        finally
        {
            _isRebindingRules = false;
        }
    }

    private void RefreshBinEditChoices()
    {
        var previousSymbol = (EditTargetBinComboBox.SelectedItem as BinChoice)?.Symbol;
        var choices = _session.RuleRows
            .Select(rule => new BinChoice(
                rule.Symbol,
                $"{rule.Symbol} | {rule.Category} | {rule.DisplayName}"))
            .ToArray();

        EditTargetBinComboBox.ItemsSource = choices;
        EditTargetBinComboBox.SelectedItem =
            choices.FirstOrDefault(choice => string.Equals(
                choice.Symbol,
                previousSymbol,
                StringComparison.Ordinal)) ??
            choices.FirstOrDefault();

        UpdateBinEditState();
    }

    private void UpdateBinEditState()
    {
        var count = _session.SelectedIndices.Count;
        EditSelectionCountText.Text = count == 0
            ? "尚未选中芯片。"
            : $"当前选中 {count:N0} 个芯片。";
        ApplyBinEditButton.IsEnabled = count > 0;
    }

    private void OnApplyBinEditClick(object sender, RoutedEventArgs e)
    {
        var rawCustom = EditNewBinTextBox.Text;
        if (rawCustom.Length > 0 && string.IsNullOrWhiteSpace(rawCustom))
        {
            MessageBox.Show(
                Window.GetWindow(this),
                "Bin 符号不能为空，且不能包含空白字符。",
                "修改失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var symbol = rawCustom.Length > 0
            ? rawCustom.Trim()
            : (EditTargetBinComboBox.SelectedItem as BinChoice)?.Symbol;

        if (string.IsNullOrWhiteSpace(symbol) || symbol.Any(char.IsWhiteSpace))
        {
            MessageBox.Show(
                Window.GetWindow(this),
                "Bin 符号不能为空，且不能包含空白字符。",
                "修改失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (!_session.ChangeSelectedCellsBin(symbol))
        {
            return;
        }

        _useRecalculatedHeaderStatistics = false;
        EditNewBinTextBox.Clear();

        MapControl.ReplaceDocumentPreservingViewport(_session.CurrentDocument!);
        MapControl.Rules = _session.CurrentRules;
        BindSessionCollections();
        RefreshBinEditChoices();
        UpdateSummary();
        UpdateSelectionStatisticsText();
        UpdateSaveState();
    }

    private void RefreshAfterRuleSetChange()
    {
        _isRebindingRules = true;
        try
        {
            MapControl.Rules = _session.CurrentRules;
            BindSessionCollections();
            RefreshBinEditChoices();
            UpdateSummary();
            UpdateSelectionStatisticsText();
            MapControl.RequestRender();
            UpdateSaveState();
        }
        finally
        {
            _isRebindingRules = false;
        }
    }
    private void BindSessionCollections()
    {
        UnsubscribeFromRuleRows(_subscribedRuleRows);
        RulesGrid.ItemsSource = _session.RuleRows;
        LegendList.ItemsSource = _session.LegendItems;
        SubscribeToRuleRows(_session.RuleRows);
    }

    private void SubscribeToRuleRows(IReadOnlyList<BinRuleViewModel> rows)
    {
        foreach (var row in rows)
        {
            row.Changed += OnRuleChanged;
        }

        _subscribedRuleRows = rows;
    }

    private void UnsubscribeFromRuleRows(IReadOnlyList<BinRuleViewModel> rows)
    {
        foreach (var row in rows)
        {
            row.Changed -= OnRuleChanged;
        }
    }

    private void CommitRuleEdits()
    {
        RulesGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        RulesGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }

    private static bool IsConfigurationException(Exception exception)
        => exception is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException;

    private void ShowConfigurationError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "配置操作失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    private void UpdateViewportStatus()
        => ViewportStatusText.Text = $"Zoom: {MapControl.Viewport.Zoom:P0}  Rotation: {MapControl.RotationText}";

    private void UpdateSummary()
    {
        var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(_session.SettingsWarningMessage))
        {
            warnings.Add(_session.SettingsWarningMessage);
        }

        var document = _session.CurrentDocument;
        if (document is null)
        {
            FileSummaryText.Text = "尚未打开文件。";
            HeaderStatisticsText.Text = "PASS: -    FAIL: -";
            ActualStatisticsText.Text = "打开文件后显示矩阵重算结果。";
            FilteredStatisticsText.Text = "打开文件后显示当前筛选统计。";
            ApplyWarnings(warnings);
            return;
        }

        var metadata = document.Metadata;
        var extraHeaders = metadata.AdditionalHeaders.Count == 0
            ? string.Empty
            : "\n" + string.Join(
                "\n",
                metadata.AdditionalHeaders
                    .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(pair => $"{pair.Key}: {pair.Value}"));

        FileSummaryText.Text =
            $"格式: {document.Format}\n" +
            $"设备: {DisplayValue(metadata.Device)}\n" +
            $"Lot No: {DisplayValue(metadata.LotNo)}\n" +
            $"Wafer ID: {DisplayValue(metadata.WaferId)}\n" +
            $"Flat Zone: {DisplayValue(metadata.FlatZone)}\n" +
            $"坐标范围: X 0-{document.Width - 1}, Y 0-{document.Height - 1}\n" +
            $"文件: {_session.CurrentFilePath}" +
            extraHeaders;
        var statistics = _session.Statistics;
        var showRecalculatedHeaders =
            _useRecalculatedHeaderStatistics && document.Format == WaferMapFormat.Classic;
        HeaderStatisticsText.Text = showRecalculatedHeaders
            ? $"PASS: {statistics.PassCount:N0}    FAIL: {statistics.FailCount:N0}"
            : $"PASS: {DisplayCount(metadata.HeaderPass)}    FAIL: {DisplayCount(metadata.HeaderFail)}";
        ActualStatisticsText.Text =
            $"矩阵位置: {document.CellCount:N0}    纳入统计: {statistics.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义分类: {statistics.CustomCount:N0}\n" +
            $"良率: {statistics.YieldPercent:F2}%";

        var filtered = _session.FilteredStatistics;
        FilteredStatisticsText.Text =
            $"可见位置: {filtered.TotalCells:N0}    纳入统计: {filtered.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {filtered.NoDieCount:N0}    有芯片: {filtered.HasDieCount:N0}\n" +
            $"Pass: {filtered.PassCount:N0}    Fail: {filtered.FailCount:N0}\n" +
            $"自定义分类: {filtered.CustomCount:N0}\n" +
            $"良率: {filtered.YieldPercent:F2}%";

        if (!showRecalculatedHeaders && metadata.HeaderPass is int headerPass &&
            headerPass != statistics.PassCount)
        {
            warnings.Add($"文件头 PASS={headerPass:N0}，重算 PASS={statistics.PassCount:N0}");
        }

        if (!showRecalculatedHeaders && metadata.HeaderFail is int headerFail &&
            headerFail != statistics.FailCount)
        {
            warnings.Add($"文件头 FAIL={headerFail:N0}，重算 FAIL={statistics.FailCount:N0}");
        }

        var pendingCount = _session.RuleRows.Count(row => !row.IsConfirmed);
        if (pendingCount > 0)
        {
            warnings.Add($"{pendingCount:N0} 个 Bin 符号待确认");
        }

        ApplyWarnings(warnings);
    }
    private void UpdateSelectionStatisticsText()
    {
        var statistics = _session.SelectionStatistics;
        if (statistics.TotalCells == 0)
        {
            SelectionStatisticsText.Text = "尚未框选单元格。";
            return;
        }

        var binText = statistics.BinCounts.Count == 0
            ? "各 Bin: 无"
            : "各 Bin:\n" + string.Join(
                "\n",
                statistics.BinCounts
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => $"  {pair.Key}: {pair.Value:N0}"));

        SelectionStatisticsText.Text =
            $"选中总数: {statistics.TotalCells:N0}\n" +
            $"纳入统计: {statistics.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义分类: {statistics.CustomCount:N0}\n" +
            $"选中区域良率: {statistics.YieldPercent:F2}%\n" +
            binText;
    }

    private void ApplyWarnings(IReadOnlyCollection<string> warnings)
    {
        if (warnings.Count == 0)
        {
            WarningText.Text = string.Empty;
            WarningStatusText.Text = "无警告";
            return;
        }

        WarningText.Text = "警告：" + string.Join("；", warnings);
        WarningStatusText.Text = string.Join(" | ", warnings);
    }
    private static string GetCategoryText(BinCategory category) => category switch
    {
        BinCategory.NoDie => "无芯片",
        BinCategory.Pass => "Pass",
        BinCategory.Fail => "Fail",
        _ => "自定义"
    };

    private static string DisplayValue(string value)
        => string.IsNullOrWhiteSpace(value) ? "-" : value;

    private static string DisplayCount(int? value)
        => value?.ToString("N0") ?? "-";
}
