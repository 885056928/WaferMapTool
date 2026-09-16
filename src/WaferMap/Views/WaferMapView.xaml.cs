using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Services;
using WaferMap.ViewModels;

namespace WaferMap.Views;

public partial class WaferMapView : UserControl
{
    private readonly WaferMapSession _session = new();
    private IReadOnlyList<BinRuleViewModel> _subscribedRuleRows = Array.Empty<BinRuleViewModel>();
    private IReadOnlyList<int> _searchMatches = Array.Empty<int>();
    private int _currentSearchMatchIndex = -1;
    private InteractionMode _interactionModeBeforeTemporaryPan;
    private bool _isTemporaryPan;
    private bool _isRebindingRules;

    public WaferMapView()
    {
        InitializeComponent();

        ((DataGridComboBoxColumn)RulesGrid.Columns[1]).ItemsSource = Enum.GetValues<BinCategory>();
        RulesGrid.ItemsSource = _session.RuleRows;
        LegendList.ItemsSource = _session.LegendItems;
        SubscribeToRuleRows(_session.RuleRows);

        MapControl.Cursor = Cursors.SizeAll;
        MapControl.ViewportChanged += OnMapViewportChanged;
        MapControl.CellHovered += OnMapCellHovered;
        MapControl.SelectionChanged += OnMapSelectionChanged;

        UpdateSummary();
        UpdateViewportStatus();
        UpdateSelectionStatisticsText();
        UpdateSearchNavigationState();
    }

    public Task LoadFileAsync(string path) => LoadFileCoreAsync(path);

    private async void OnOpenClick(object sender, RoutedEventArgs e)
        => await ShowOpenFileDialogAsync();

    private async Task ShowOpenFileDialogAsync()
    {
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

    private async Task LoadFileCoreAsync(string path)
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

        MapControl.Document = _session.CurrentDocument;
        MapControl.Rules = _session.CurrentRules;
        MapControl.SelectedIndices = new HashSet<int>();
        MapControl.SearchMatches = new HashSet<int>();
        MapControl.HighlightedSymbol = null;
        _searchMatches = Array.Empty<int>();
        _currentSearchMatchIndex = -1;
        SearchBox.Clear();
        _session.SetSelection(Array.Empty<int>());
        SelectionStatusText.Text = "Selection: 0";

        BindSessionCollections();
        EmptyStateText.Visibility = Visibility.Collapsed;
        UpdateSummary();
        UpdateSelectionStatisticsText();
        UpdateViewportStatus();
        UpdateSearchNavigationState();
        MapControl.InvalidateVisual();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (!TryGetFirstTextFile(e.Data, out var path))
        {
            return;
        }

        e.Handled = true;
        _ = LoadFileCoreAsync(path);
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

    private void OnFitClick(object sender, RoutedEventArgs e)
    {
        MapControl.FitToView();
        UpdateViewportStatus();
    }

    private void OnActualSizeClick(object sender, RoutedEventArgs e)
    {
        if (MapControl.Document is null)
        {
            return;
        }

        var displaySize = RotationMath.GetDisplaySize(
            MapControl.Document.Width,
            MapControl.Document.Height,
            MapControl.Viewport.Rotation);
        MapControl.Viewport.Zoom = 1;
        MapControl.Viewport.CenterX = displaySize.X / 2d;
        MapControl.Viewport.CenterY = displaySize.Y / 2d;
        MapControl.InvalidateVisual();
        UpdateViewportStatus();
    }

    private void OnRotateClick(object sender, RoutedEventArgs e)
    {
        MapControl.RotateClockwise();
        UpdateViewportStatus();
    }

    private void OnPanClick(object sender, RoutedEventArgs e)
        => MapControl.InteractionMode = InteractionMode.Pan;

    private void OnSelectClick(object sender, RoutedEventArgs e)
        => MapControl.InteractionMode = InteractionMode.Select;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            e.Handled = true;
            _ = ShowOpenFileDialogAsync();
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
            case Key.Space when !e.IsRepeat && !_isTemporaryPan && MapControl.Document is not null:
                _interactionModeBeforeTemporaryPan = MapControl.InteractionMode;
                _isTemporaryPan = true;
                MapControl.InteractionMode = InteractionMode.Pan;
                e.Handled = true;
                break;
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

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _isTemporaryPan)
        {
            RestoreTemporaryPan();
            e.Handled = true;
        }
    }

    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => RestoreTemporaryPan();

    private void RestoreTemporaryPan()
    {
        if (!_isTemporaryPan)
        {
            return;
        }

        _isTemporaryPan = false;
        MapControl.InteractionMode = _interactionModeBeforeTemporaryPan;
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
        SelectionStatusText.Text = "Selection: 0";
        UpdateSelectionStatisticsText();
        ClearSearch();
        MapControl.InvalidateVisual();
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
            : $"X: {e.X}  Y: {e.Y}  Bin: {e.Symbol}  {GetCategoryText(e.Category)}  {e.DisplayName}";
    }

    private void OnMapSelectionChanged(object? sender, WaferMap.Controls.SelectionChangedEventArgs e)
    {
        _session.SetSelection(e.CellIndices);
        MapControl.SelectedIndices = e.CellIndices.ToHashSet();
        SelectionStatusText.Text = $"Selection: {e.CellIndices.Count}";
        UpdateSelectionStatisticsText();
        MapControl.InvalidateVisual();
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
            _session.ImportProfile(dialog.FileName);
            RefreshAfterRuleSetChange();
            MessageBox.Show(
                Window.GetWindow(this),
                "配置已导入。点击“保存”可持久化当前规则。",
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
                MapControl.Viewport.Rotation);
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
                    LogicalViewportHeight = Math.Max(1, (int)Math.Round(MapControl.ActualHeight))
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
            _session.ResetRules();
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
            _session.ApplyRuleChanges();
            MapControl.Rules = _session.CurrentRules;
            BindSessionCollections();
            UpdateSummary();
            UpdateSelectionStatisticsText();
            MapControl.InvalidateVisual();
        }
        finally
        {
            _isRebindingRules = false;
        }
    }

    private void RefreshAfterRuleSetChange()
    {
        _isRebindingRules = true;
        try
        {
            MapControl.Rules = _session.CurrentRules;
            BindSessionCollections();
            UpdateSummary();
            UpdateSelectionStatisticsText();
            MapControl.InvalidateVisual();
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
        => exception is JsonException or IOException or UnauthorizedAccessException;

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
        var document = _session.CurrentDocument;
        if (document is null)
        {
            FileSummaryText.Text = "尚未打开文件。";
            HeaderStatisticsText.Text = "PASS: -    FAIL: -";
            ActualStatisticsText.Text = "打开文件后显示矩阵重算结果。";
            WarningText.Text = string.Empty;
            WarningStatusText.Text = "无警告";
            return;
        }

        var metadata = document.Metadata;
        FileSummaryText.Text =
            $"设备: {DisplayValue(metadata.Device)}\n" +
            $"Lot No: {DisplayValue(metadata.LotNo)}\n" +
            $"Wafer ID: {DisplayValue(metadata.WaferId)}\n" +
            $"Flat Zone: {DisplayValue(metadata.FlatZone)}\n" +
            $"坐标范围: X 0-{document.Width - 1}, Y 0-{document.Height - 1}\n" +
            $"文件: {_session.CurrentFilePath}";

        HeaderStatisticsText.Text =
            $"PASS: {DisplayCount(metadata.HeaderPass)}    FAIL: {DisplayCount(metadata.HeaderFail)}";

        var statistics = _session.Statistics;
        ActualStatisticsText.Text =
            $"参与统计: {statistics.TotalCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义问题: {statistics.CustomCount:N0}\n" +
            $"良率: {statistics.YieldPercent:F2}%";

        var warnings = new List<string>();
        if (metadata.HeaderPass is int headerPass && headerPass != statistics.PassCount)
        {
            warnings.Add($"文件头 PASS={headerPass:N0}，重算 PASS={statistics.PassCount:N0}");
        }

        if (metadata.HeaderFail is int headerFail && headerFail != statistics.FailCount)
        {
            warnings.Add($"文件头 FAIL={headerFail:N0}，重算 FAIL={statistics.FailCount:N0}");
        }

        var pendingCount = _session.RuleRows.Count(row => !row.IsConfirmed);
        if (pendingCount > 0)
        {
            warnings.Add($"{pendingCount:N0} 个 Bin 符号待确认");
        }

        if (warnings.Count == 0)
        {
            WarningText.Text = string.Empty;
            WarningStatusText.Text = "无警告";
            return;
        }

        WarningText.Text = "警告：" + string.Join("；", warnings);
        WarningStatusText.Text = string.Join(" | ", warnings);
    }

    private void UpdateSelectionStatisticsText()
    {
        var statistics = _session.SelectionStatistics;
        if (statistics.TotalCells == 0)
        {
            SelectionStatisticsText.Text = "尚未框选单元格。";
            return;
        }

        SelectionStatisticsText.Text =
            $"选中总数: {statistics.TotalCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义问题: {statistics.CustomCount:N0}\n" +
            $"选中区域良率: {statistics.YieldPercent:F2}%";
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
