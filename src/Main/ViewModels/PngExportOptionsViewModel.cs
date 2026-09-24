using Main.Infrastructure;
using Main.Services;
using WaferMap.Services;
namespace Main.ViewModels;
/// <summary>
/// PNG 选项对话框：维护导出范围与倍率，校验成功后通过事件请求视图关闭。
/// </summary>
internal sealed class PngExportOptionsViewModel : ObservableObject
{
    #region 输入状态

    private string _scaleText = "2";
    private PngExportMode _mode = PngExportMode.FullMap;
    private bool _statistics, _legend;
    #endregion

    #region 选项绑定与确认结果

    public string ScaleText { get => _scaleText; set => SetProperty(ref _scaleText, value); }
    public PngExportMode Mode { get => _mode; set { if (SetProperty(ref _mode, value)) { RaisePropertyChanged(nameof(IsFullMap)); RaisePropertyChanged(nameof(IsCurrentView)); } } }
    /// <summary>
    /// 单选按钮取消选中时不反向设置模式，避免两组绑定相互覆盖。
    /// </summary>
    public bool IsFullMap { get => Mode == PngExportMode.FullMap; set { if (value) Mode = PngExportMode.FullMap; } }
    public bool IsCurrentView { get => Mode == PngExportMode.CurrentView; set { if (value) Mode = PngExportMode.CurrentView; } }
    public bool IncludeStatistics { get => _statistics; set => SetProperty(ref _statistics, value); }
    public bool IncludeLegend { get => _legend; set => SetProperty(ref _legend, value); }
    public PngDialogResult? Result { get; private set; }
    #endregion

    #region 对话框命令与关闭请求

    public RelayCommand ConfirmCommand { get; }
    public RelayCommand CancelCommand { get; }
    public event EventHandler<bool>? CloseRequested;
    #endregion

    #region 初始化与倍率校验

    public PngExportOptionsViewModel(IUserDialogService dialogs)
    {
        ConfirmCommand = new(() =>
        {
            if (!int.TryParse(ScaleText.Trim(), out var scale) || scale < 1)
            { dialogs.ShowError("倍率无效", "输出倍率必须是大于等于 1 的整数。"); return; }
            Result = new(Mode, scale, IncludeStatistics, IncludeLegend);
            CloseRequested?.Invoke(this, true);
        });
        CancelCommand = new(() => { Result = null; CloseRequested?.Invoke(this, false); });
    }

    #endregion
}
