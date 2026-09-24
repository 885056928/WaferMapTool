using System.ComponentModel;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Abstractions;
namespace Main.ViewModels;
internal sealed class EditingViewModel : ObservableObject, IDisposable
{
    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IUserDialogService _dialogs;
    private string _newBinText = "";
    private BinChoice? _selectedBin;
    public IReadOnlyList<BinChoice> BinChoices { get; private set; } = Array.Empty<BinChoice>();
    public string SelectionCountText => _session.SelectedIndices.Count == 0 ? "尚未选中芯片。" : $"当前选中 {_session.SelectedIndices.Count:N0} 个芯片。";
    public string NewBinText { get => _newBinText; set { if (SetProperty(ref _newBinText, value)) ApplyCommand.NotifyCanExecuteChanged(); } }
    public BinChoice? SelectedBin { get => _selectedBin; set { if (SetProperty(ref _selectedBin, value)) ApplyCommand.NotifyCanExecuteChanged(); } }
    public RelayCommand ApplyCommand { get; }
    public event EventHandler? DocumentEdited;
    public EditingViewModel(IWaferMapSession session, OperationState state, IUserDialogService dialogs)
    {
        _session = session; _state = state; _dialogs = dialogs;
        ApplyCommand = new(Apply, () => state.IsIdle && session.SelectedIndices.Count > 0 && GetSymbol() is not null);
        _state.PropertyChanged += OnChanged; _session.PropertyChanged += OnChanged; Refresh();
    }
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
    public void Dispose() { _state.PropertyChanged -= OnChanged; _session.PropertyChanged -= OnChanged; }
}
