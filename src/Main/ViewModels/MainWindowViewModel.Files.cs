using System.IO;
using System.Text.Json;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Models;
using WaferMap.Parsing;
namespace Main.ViewModels;
/// <summary>
/// 主窗口文件流程：统一处理打开、保存以及关闭前的未保存确认。
/// </summary>
internal sealed partial class MainWindowViewModel
{
    #region 方法

    /// <summary>
    /// 供拖放和启动路径调用；先占用操作状态，再提交表格输入并确认未保存修改。
    /// </summary>
    public async Task OpenFileAsync(string path)
    {
        if (_disposed) return;
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        try
        {
            if (!Configuration.CommitRules() || !await ConfirmUnsavedCoreAsync()) return;
            await LoadCoreAsync(path);
        }
        catch (Exception error) when (IsOperationException(error)) { ShowError("打开文件失败", error); }
    }
    private async Task OpenDialogAsync()
    {
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        try
        {
            if (!Configuration.CommitRules() || !await ConfirmUnsavedCoreAsync()) return;
            _state.SetPhase(OperationKind.Confirming);
            var path = _dialogs.ChooseFile(FilePurpose.OpenMap);
            if (path is not null) await LoadCoreAsync(path);
        }
        catch (Exception error) when (IsOperationException(error)) { ShowError("打开文件失败", error); }
    }
    private async Task LoadCoreAsync(string path)
    {
        _state.SetPhase(OperationKind.Loading);
        await _session.LoadFileAsync(path);
        RefreshAfterLoad();
    }

    private async Task SaveAsync()
    {
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        try { if (Configuration.CommitRules()) await SaveCoreAsync(); }
        catch (Exception error) when (IsOperationException(error)) { ShowError("保存失败", error); }
    }
    /// <summary>
    /// 复用调用方持有的操作租约，避免确认流程中的保存被自身忙碌状态拒绝。取消或失败返回 false。
    /// </summary>
    private async Task<bool> SaveCoreAsync()
    {
        if (!_session.CanSave) return true;
        var name = _session.CurrentFilePath is null ? "wafermap_modified.txt"
            : Path.GetFileNameWithoutExtension(_session.CurrentFilePath) + "_modified.txt";
        var path = _dialogs.ChooseFile(FilePurpose.SaveMap, name);
        if (path is null) return false;
        _state.SetPhase(OperationKind.Saving);
        try
        {
            await _session.SaveModifiedAsync(path);
            if (_session.CurrentDocument?.Format == WaferMapFormat.Classic) Statistics.SetSavedHeaderStatistics(true);
            return true;
        }
        catch (Exception error) when (IsOperationException(error)) { ShowError("保存失败", error); return false; }
    }

    private async Task<bool> ConfirmUnsavedCoreAsync()
    {
        if (!_session.IsDirty) return true;
        return _dialogs.ConfirmUnsavedChanges() switch
        {
            UnsavedDecision.Save => await SaveCoreAsync(),
            UnsavedDecision.Discard => true,
            _ => false
        };
    }
    /// <summary>
    /// 只返回是否允许关闭，不直接操作窗口；忙碌、提交失败或取消保存均拒绝关闭。
    /// </summary>
    public async Task<bool> RequestCloseAsync()
    {
        if (_disposed) return true;
        if (Picking.IsActive)
        {
            _dialogs.ShowInformation("模拟挑料尚未结束", "请先结束模拟挑料，再关闭窗口。");
            return false;
        }
        if (PathSimulation.IsActive)
        {
            _dialogs.ShowInformation("模拟路径尚未结束", "请先结束模拟路径，再关闭窗口。");
            return false;
        }
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return false;
        try { return Configuration.CommitRules() && await ConfirmUnsavedCoreAsync(); }
        catch (Exception error) when (IsOperationException(error)) { ShowError("保存失败", error); return false; }
    }

    private static bool IsOperationException(Exception error) => error is IOException or UnauthorizedAccessException
        or ArgumentException or InvalidOperationException or OverflowException or WaferMapParseException or JsonException;

    #endregion
}
