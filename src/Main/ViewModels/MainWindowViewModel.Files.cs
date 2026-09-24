using System.IO;
using System.Text.Json;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Models;
using WaferMap.Parsing;
namespace Main.ViewModels;
internal sealed partial class MainWindowViewModel
{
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
    public async Task<bool> RequestCloseAsync()
    {
        if (_disposed) return true;
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return false;
        try { return Configuration.CommitRules() && await ConfirmUnsavedCoreAsync(); }
        catch (Exception error) when (IsOperationException(error)) { ShowError("保存失败", error); return false; }
    }
    private static bool IsOperationException(Exception error) => error is IOException or UnauthorizedAccessException
        or ArgumentException or InvalidOperationException or OverflowException or WaferMapParseException or JsonException;
}
