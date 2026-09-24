using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WaferMap.Services;
using WaferMap.ViewModels;

namespace Main;

public partial class MainWindow
{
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
        if (IsBusy)
        {
            e.Handled = true;
            return;
        }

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
}
