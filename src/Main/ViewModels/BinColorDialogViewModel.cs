using Main.Infrastructure;
using Main.Services;
using SkiaSharp;
namespace Main.ViewModels;
/// <summary>
/// 颜色对话框：提供调色板、输入预览和标准化颜色结果。
/// </summary>
internal sealed class BinColorDialogViewModel : ObservableObject
{
    #region 调色板与颜色绑定

    public static IReadOnlyList<string> Palette { get; } = new[] {
        "#E53935", "#FB8C00", "#8E24AA", "#3949AB", "#00ACC1", "#7CB342", "#FDD835",
        "#D81B60", "#6D4C41", "#546E7A", "#5E35B1", "#00897B", "#C62828", "#EF6C00",
        "#AD1457", "#55B96A", "#6B7280", "#00BCD4", "#FF9800", "#9C27B0" };
    public IReadOnlyList<string> Colors => Palette;
    private string _colorText;
    public string ColorText { get => _colorText; set { if (SetProperty(ref _colorText, value)) RaisePropertyChanged(nameof(PreviewColorHex)); } }
    /// <summary>
    /// 无效的中间输入使用透明预览；确认命令仍需校验后才能返回结果。
    /// </summary>
    public string PreviewColorHex => SKColor.TryParse(ColorText.Trim(), out var color) ? Normalize(color) : "#00000000";
    public string? Result { get; private set; }
    #endregion

    #region 命令与关闭请求

    public RelayCommand ConfirmCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand<string> SelectPaletteCommand { get; }
    public event EventHandler<bool>? CloseRequested;
    #endregion

    #region 初始化与输入校验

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
    #endregion

    #region 颜色格式化

    /// <summary>
    /// 不透明颜色输出 RGB，带透明度的颜色输出 ARGB。
    /// </summary>
    private static string Normalize(SKColor color) => color.Alpha == byte.MaxValue
        ? $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}" : $"#{color.Alpha:X2}{color.Red:X2}{color.Green:X2}{color.Blue:X2}";

    #endregion
}
