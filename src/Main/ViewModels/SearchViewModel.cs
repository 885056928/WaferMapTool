using System.ComponentModel;
using Main.Infrastructure;
using Main.Presentation;
using WaferMap.Abstractions;
using WaferMap.Services;
namespace Main.ViewModels;
/// <summary>
/// 地图搜索：维护匹配位置、循环导航和图例高亮，通过适配器更新地图。
/// </summary>
internal sealed class SearchViewModel : ObservableObject, IDisposable
{
    #region 依赖与搜索状态

    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IWaferMapPresenter _map;
    private string _searchText = "";
    private string? _highlight;
    private IReadOnlyList<int> _matches = Array.Empty<int>();
    private int _index = -1;
    #endregion

    #region 搜索输入与命令

    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }
    public RelayCommand SearchCommand { get; }
    public RelayCommand PreviousCommand { get; }
    public RelayCommand NextCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand<string> ToggleHighlightCommand { get; }
    #endregion

    #region 初始化

    public SearchViewModel(IWaferMapSession session, OperationState state, IWaferMapPresenter map)
    {
        _session = session; _state = state; _map = map;
        SearchCommand = new(Search, () => state.IsIdle && session.CurrentDocument is not null);
        PreviousCommand = new(() => Navigate(-1), () => state.IsIdle && _matches.Count > 0);
        NextCommand = new(() => Navigate(1), () => state.IsIdle && _matches.Count > 0);
        ClearCommand = new(Clear, () => state.IsIdle);
        ToggleHighlightCommand = new(symbol => { _highlight = _highlight == symbol ? null : symbol; map.SetHighlightedSymbol(_highlight); },
            _ => state.IsIdle && session.CurrentDocument is not null);
        state.PropertyChanged += OnChanged; session.PropertyChanged += OnChanged;
    }
    #endregion

    #region 搜索与匹配导航

    private void Search()
    {
        if (_session.CurrentDocument is not { } document) return;
        _matches = WaferMapSearchService.Search(document, _session.CurrentRules, SearchText);
        _index = _matches.Count > 0 ? 0 : -1;
        _map.SetSearchMatches(_matches);
        if (_index >= 0) _map.CenterOnCell(_matches[_index]);
        RefreshCommands();
    }
    /// <summary>
    /// 按偏移循环访问匹配项；命令仅在存在匹配且操作空闲时可用。
    /// </summary>
    private void Navigate(int offset)
    {
        if (_matches.Count == 0) return;
        _index = (_index + offset + _matches.Count) % _matches.Count;
        _map.CenterOnCell(_matches[_index]);
    }
    #endregion

    #region 清除搜索与文档切换重置

    /// <summary>
    /// 清除搜索输入及匹配标记，保留独立的图例高亮。
    /// </summary>
    public void Clear()
    {
        SearchText = ""; _matches = Array.Empty<int>(); _index = -1;
        _map.SetSearchMatches(_matches); RefreshCommands();
    }
    /// <summary>
    /// 加载新文档时同时清除搜索和高亮，避免沿用上一份文档的状态。
    /// </summary>
    public void Reset()
    {
        Clear(); _highlight = null; _map.SetHighlightedSymbol(null);
    }
    #endregion

    #region 命令状态与资源释放

    private void RefreshCommands()
    {
        SearchCommand.NotifyCanExecuteChanged(); PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged(); ClearCommand.NotifyCanExecuteChanged(); ToggleHighlightCommand.NotifyCanExecuteChanged();
    }
    private void OnChanged(object? sender, PropertyChangedEventArgs e) => RefreshCommands();
    public void Dispose() { _state.PropertyChanged -= OnChanged; _session.PropertyChanged -= OnChanged; }

    #endregion
}
