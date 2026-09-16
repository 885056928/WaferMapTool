using System.Windows;
using WaferMap.Services;

namespace WaferMap.Views;

public partial class PngExportOptionsDialog : Window
{
    public PngExportOptionsDialog()
    {
        InitializeComponent();
    }

    public PngExportMode ExportMode => CurrentViewRadio.IsChecked == true
        ? PngExportMode.CurrentView
        : PngExportMode.FullMap;

    public int Scale { get; private set; } = 2;

    public bool IncludeStatistics => StatisticsCheckBox.IsChecked == true;

    public bool IncludeLegend => LegendCheckBox.IsChecked == true;

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        var text = ScaleTextBox.Text.Trim();
        if (!int.TryParse(text, out var scale) || scale < 1)
        {
            MessageBox.Show(
                this,
                "输出倍率必须是大于等于 1 的整数。",
                "倍率无效",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        Scale = scale;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
        => DialogResult = false;
}