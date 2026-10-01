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
    #region 属性

    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IWaferMapPresenter _map;
    private string _searchText = "";
    private string? _highlight;
    private string? _appliedQuery;
    private IReadOnlyList<int> _matches = Array.Empty<int>();
    private int _index = -1;

    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }

    #endregion

    #region 命令

    public RelayCommand SearchCommand { get; }
    public RelayCommand PreviousCommand { get; }
    public RelayCommand NextCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand<string> ToggleHighlightCommand { get; }

    #endregion

    #region 方法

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

    /// <summary>
    /// 使用当前文档和规则重新匹配，并定位首项；无结果时禁用循环导航。
    /// </summary>
    private void Search()
    {
        if (_session.CurrentDocument is not { } document) return;
        _appliedQuery = SearchText;
        _matches = WaferMapSearchService.Search(document, _session.CurrentRules, _appliedQuery);
        _index = _matches.Count > 0 ? 0 : -1;
        _map.SetSearchMatches(_matches);
        if (_index >= 0) _map.CenterOnCell(_matches[_index]);
        RefreshCommands();
    }
    /// <summary>
    /// 编辑或规则变更完成后同步已执行查询；保留导航锚点且不自动居中，输入草稿不参与重算。
    /// </summary>
    public void RefreshMatches()
    {
        if (_appliedQuery is null || _session.CurrentDocument is not { } document) return;
        var previousCell = _index >= 0 ? _matches[_index] : -1;
        _matches = WaferMapSearchService.Search(document, _session.CurrentRules, _appliedQuery);
        _index = -1;
        for (var index = 0; index < _matches.Count; index++)
        {
            if (_matches[index] != previousCell) continue;
            _index = index;
            break;
        }
        _map.SetSearchMatches(_matches);
        RefreshCommands();
    }

    /// <summary>
    /// 按偏移循环访问匹配项；命令仅在存在匹配且操作空闲时可用。
    /// </summary>
    private void Navigate(int offset)
    {
        if (_matches.Count == 0) return;
        // 原导航项已不匹配时，下一项从首项开始，上一项从末项开始。
        _index = _index < 0
            ? offset > 0 ? 0 : _matches.Count - 1
            : (_index + offset + _matches.Count) % _matches.Count;
        _map.CenterOnCell(_matches[_index]);
    }

    /// <summary>
    /// 清除搜索输入及匹配标记，保留独立的图例高亮。
    /// </summary>
    public void Clear()
    {
        SearchText = ""; _appliedQuery = null; _matches = Array.Empty<int>(); _index = -1;
        _map.SetSearchMatches(_matches); RefreshCommands();
    }
    /// <summary>
    /// 加载新文档时同时清除搜索和高亮，避免沿用上一份文档的状态。
    /// </summary>
    public void Reset()
    {
        Clear(); _highlight = null; _map.SetHighlightedSymbol(null);
    }

    private void RefreshCommands()
    {
        SearchCommand.NotifyCanExecuteChanged(); PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged(); ClearCommand.NotifyCanExecuteChanged(); ToggleHighlightCommand.NotifyCanExecuteChanged();
    }
    private void OnChanged(object? sender, PropertyChangedEventArgs e) => RefreshCommands();
    public void Dispose() { _state.PropertyChanged -= OnChanged; _session.PropertyChanged -= OnChanged; }

    #endregion
}
