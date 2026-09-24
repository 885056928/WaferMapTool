using System.Windows;

namespace Main;

public partial class MainWindow
{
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
}
