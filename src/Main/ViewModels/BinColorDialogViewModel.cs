using Main.Infrastructure;
using Main.Services;
using SkiaSharp;
namespace Main.ViewModels;
internal sealed class BinColorDialogViewModel : ObservableObject
{
    public static IReadOnlyList<string> Palette { get; } = new[] {
        "#E53935", "#FB8C00", "#8E24AA", "#3949AB", "#00ACC1", "#7CB342", "#FDD835",
        "#D81B60", "#6D4C41", "#546E7A", "#5E35B1", "#00897B", "#C62828", "#EF6C00",
        "#AD1457", "#55B96A", "#6B7280", "#00BCD4", "#FF9800", "#9C27B0" };
    public IReadOnlyList<string> Colors => Palette;
    private string _colorText;
    public string ColorText { get => _colorText; set { if (SetProperty(ref _colorText, value)) RaisePropertyChanged(nameof(PreviewColorHex)); } }
    public string PreviewColorHex => SKColor.TryParse(ColorText.Trim(), out var color) ? Normalize(color) : "#00000000";
    public string? Result { get; private set; }
    public RelayCommand ConfirmCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand<string> SelectPaletteCommand { get; }
    public event EventHandler<bool>? CloseRequested;
    public BinColorDialogViewModel(IUserDialogService dialogs, string currentColor)
    {
        _colorText = string.IsNullOrWhiteSpace(currentColor) ? "#D32F2F" : currentColor.Trim();
        SelectPaletteCommand = new(value => ColorText = value);
        ConfirmCommand = new(() =>
        {
            if (!SKColor.TryParse(ColorText.Trim(), out var color))
            { dialogs.ShowError("颜色无效", "颜色格式无效。请输入 #RRGGBB 或 #AARRGGBB。"); return; }
            Result = Normalize(color); CloseRequested?.Invoke(this, true);
        });
        CancelCommand = new(() => { Result = null; CloseRequested?.Invoke(this, false); });
    }
    private static string Normalize(SKColor color) => color.Alpha == byte.MaxValue
        ? $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}" : $"#{color.Alpha:X2}{color.Red:X2}{color.Green:X2}{color.Blue:X2}";
}
