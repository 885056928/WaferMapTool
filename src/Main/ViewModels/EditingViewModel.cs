using System.ComponentModel;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Abstractions;
namespace Main.ViewModels;
/// <summary>
/// 芯片编辑面板：校验目标 Bin，并将修改应用到会话中的当前选区。
/// </summary>
internal sealed class EditingViewModel : ObservableObject, IDisposable
{
    #region 依赖与编辑状态

    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IUserDialogService _dialogs;
    private string _newBinText = "";
    private BinChoice? _selectedBin;
    #endregion

    #region 界面绑定属性

    public IReadOnlyList<BinChoice> BinChoices { get; private set; } = Array.Empty<BinChoice>();
    public string SelectionCountText => _session.SelectedIndices.Count == 0 ? "尚未选中芯片。" : $"当前选中 {_session.SelectedIndices.Count:N0} 个芯片。";
    public string NewBinText { get => _newBinText; set { if (SetProperty(ref _newBinText, value)) ApplyCommand.NotifyCanExecuteChanged(); } }
    public BinChoice? SelectedBin { get => _selectedBin; set { if (SetProperty(ref _selectedBin, value)) ApplyCommand.NotifyCanExecuteChanged(); } }
    #endregion

    #region 命令与编辑完成事件

    public RelayCommand ApplyCommand { get; }
    public event EventHandler? DocumentEdited;
    #endregion

    #region 初始化

    public EditingViewModel(IWaferMapSession session, OperationState state, IUserDialogService dialogs)
    {
        _session = session; _state = state; _dialogs = dialogs;
        ApplyCommand = new(Apply, () => state.IsIdle && session.SelectedIndices.Count > 0 && GetSymbol() is not null);
        _state.PropertyChanged += OnChanged; _session.PropertyChanged += OnChanged; Refresh();
    }
    #endregion

    #region 输入校验与选区修改

    /// <summary>
    /// 优先使用手动输入；未输入时使用下拉选择，拒绝空白或包含空白字符的符号。
    /// </summary>
    private string? GetSymbol()
    {
        var value = NewBinText.Length > 0 ? NewBinText.Trim() : SelectedBin?.Symbol;
        return string.IsNullOrWhiteSpace(value) || value.Any(char.IsWhiteSpace) ? null : value;
    }
    private void Apply()
    {
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null || GetSymbol() is not { } symbol) return;
        try
        {
            if (!_session.ChangeSelectedCellsBin(symbol)) return;
            NewBinText = ""; Refresh(); DocumentEdited?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        { _dialogs.ShowError("修改失败", error.Message); }
    }
    #endregion

    #region 候选项刷新与事件处理

    /// <summary>
    /// 规则集合变化后按符号恢复原选择，避免依赖已被替换的候选对象。
    /// </summary>
    public void Refresh()
    {
        var old = SelectedBin?.Symbol;
        BinChoices = _session.RuleRows.Select(r => new BinChoice(r.Symbol, $"{r.Symbol} | {r.Category} | {r.DisplayName}")).ToArray();
        SelectedBin = BinChoices.FirstOrDefault(c => c.Symbol == old) ?? BinChoices.FirstOrDefault();
        RaisePropertyChanged(nameof(BinChoices)); RaisePropertyChanged(nameof(SelectionCountText)); ApplyCommand.NotifyCanExecuteChanged();
    }
    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender == _session && e.PropertyName == nameof(IWaferMapSession.RuleRows)) Refresh();
        RaisePropertyChanged(nameof(SelectionCountText)); ApplyCommand.NotifyCanExecuteChanged();
    }
    #endregion

    #region 释放事件订阅

    public void Dispose() { _state.PropertyChanged -= OnChanged; _session.PropertyChanged -= OnChanged; }

    #endregion
}
