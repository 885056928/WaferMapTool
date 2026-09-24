using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Main.Views;
using Microsoft.Win32;
using WaferMap.Models;
using WaferMap.ViewModels;

namespace Main;

public partial class MainWindow
{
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
}
