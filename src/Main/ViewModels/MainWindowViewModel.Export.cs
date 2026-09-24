using System.IO;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Rendering;
using WaferMap.Services;
namespace Main.ViewModels;
/// <summary>
/// 主窗口导出流程：在界面线程捕获快照，后台仅执行快照渲染和文件写入。
/// </summary>
internal sealed partial class MainWindowViewModel
{
    #region 导出命令

    public AsyncRelayCommand ExportCsvCommand { get; private set; } = null!;
    public AsyncRelayCommand ExportPngCommand { get; private set; } = null!;
    #endregion

    #region 命令初始化与状态刷新

    partial void InitializeExportCommands()
    {
        ExportCsvCommand = new(() => ExportAsync(false), CanUseMap, e => ShowError("导出失败", e));
        ExportPngCommand = new(() => ExportAsync(true), CanUseMap, e => ShowError("导出失败", e));
    }
    partial void RefreshExportCommands()
    {
        ExportCsvCommand?.NotifyCanExecuteChanged(); ExportPngCommand?.NotifyCanExecuteChanged();
    }
    #endregion

    #region 快照捕获与异步导出

    /// <summary>
    /// 先提交规则并取得路径、选项和视口，再转入导出状态；租约在成功、取消及异常时均会释放。
    /// </summary>
    private async Task ExportAsync(bool png)
    {
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null || _session.CurrentDocument is not { } document) return;
        try
        {
            if (!Configuration.CommitRules()) return;
            var name = string.IsNullOrWhiteSpace(_session.CurrentFilePath) ? "WaferMap" : Path.GetFileNameWithoutExtension(_session.CurrentFilePath);
            var path = _dialogs.ChooseFile(png ? FilePurpose.ExportPng : FilePurpose.ExportCsv, name + "_export" + (png ? ".png" : ".csv"));
            if (path is null) return;
            var parameters = png ? _dialogs.ChoosePngOptions() : new PngDialogResult(PngExportMode.FullMap, 1, false, false);
            if (parameters is null) return;
            var view = _map.CaptureViewState();
            var render = new WaferMapRenderOptions();
            render.ApplyDisplayOptions(_session.ActiveDisplayOptions);
            render.InvertX = view.InvertX; render.InvertY = view.InvertY;
            render.CategoryVisibility = _session.CategoryVisibility;
            var snapshot = new MapExportSnapshot(document, _session.CurrentRules, new PngExportOptions
            {
                Mode = parameters.Mode, Scale = parameters.Scale, Rotation = view.Rotation,
                IncludeStatistics = parameters.IncludeStatistics, IncludeLegend = parameters.IncludeLegend,
                ViewportZoom = view.Zoom, ViewportCenterX = view.CenterX, ViewportCenterY = view.CenterY,
                LogicalViewportWidth = view.Width, LogicalViewportHeight = view.Height, RenderOptions = render
            });
            _state.SetPhase(OperationKind.Exporting);
            if (await _exportOperation.RunAsync(() => { if (png) snapshot.ExportPng(path); else snapshot.ExportCsv(path); }))
                _dialogs.ShowInformation("导出成功", $"已导出到：\n{path}");
        }
        catch (Exception error) when (IsOperationException(error)) { ShowError("导出失败", error); }
    }

    #endregion
}
