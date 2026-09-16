using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SkiaSharp;

namespace WaferMap.Views;

public partial class BinColorDialog : Window, INotifyPropertyChanged
{
    public static IReadOnlyList<string> Palette { get; } = new[]
    {
        "#E53935", "#FB8C00", "#8E24AA", "#3949AB", "#00ACC1",
        "#7CB342", "#FDD835", "#D81B60", "#6D4C41", "#546E7A",
        "#5E35B1", "#00897B", "#C62828", "#EF6C00", "#AD1457",
        "#55B96A", "#6B7280", "#00BCD4", "#FF9800", "#9C27B0"
    };

    private Brush _previewBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xD3, 0x2F, 0x2F));

    public BinColorDialog()
        : this("#D32F2F")
    {
    }

    public BinColorDialog(string currentColor)
    {
        InitializeComponent();
        DataContext = this;

        SelectedColorHex = string.IsNullOrWhiteSpace(currentColor) ? "#D32F2F" : currentColor.Trim();
        ColorTextBox.Text = SelectedColorHex;
        UpdatePreview(SelectedColorHex);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Brush PreviewBrush
    {
        get => _previewBrush;
        private set
        {
            if (ReferenceEquals(_previewBrush, value))
            {
                return;
            }

            _previewBrush = value;
            OnPropertyChanged();
        }
    }

    public string SelectedColorHex { get; private set; }

    private void OnColorTextChanged(object sender, TextChangedEventArgs e)
        => UpdatePreview(ColorTextBox.Text);

    private void OnPaletteClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string color })
        {
            ColorTextBox.Text = color;
            ColorTextBox.CaretIndex = ColorTextBox.Text.Length;
        }
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        var value = ColorTextBox.Text.Trim();
        if (!SKColor.TryParse(value, out var color))
        {
            MessageBox.Show(
                this,
                "颜色格式无效。请输入 #RRGGBB 或 #AARRGGBB。",
                "颜色无效",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        SelectedColorHex = color.Alpha == byte.MaxValue
            ? $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}"
            : $"#{color.Alpha:X2}{color.Red:X2}{color.Green:X2}{color.Blue:X2}";
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
        => DialogResult = false;

    private void UpdatePreview(string value)
    {
        if (SKColor.TryParse(value.Trim(), out var color))
        {
            PreviewBrush = new SolidColorBrush(
                System.Windows.Media.Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue));
        }
        else
        {
            PreviewBrush = Brushes.Transparent;
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
