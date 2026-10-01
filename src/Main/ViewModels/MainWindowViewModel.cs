using Main.Infrastructure;
using Main.Presentation;
using Main.Services;
using System.ComponentModel;
using WaferMap.Abstractions;
namespace Main.ViewModels;
/// <summary>
/// 主窗口协调器：组合子视图模型，通过共享操作状态串行处理文件、编辑与导出流程。
/// </summary>
internal sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    #region 属性

    private readonly IWaferMapSession _session;
    private readonly IUserDialogService _dialogs;
    private readonly IWaferMapPresenter _map;
    private readonly BackgroundExportOperation _exportOperation;
    private readonly OperationState _state = new();
    private bool _disposed;
    private bool _isSidePanelPinned;
    public bool IsSidePanelPinned { get => _isSidePanelPinned; private set => SetProperty(ref _isSidePanelPinned, value); }

    public ConfigurationViewModel Configuration { get; }
    public EditingViewModel Editing { get; }
    public SearchViewModel Search { get; }
    public StatisticsViewModel Statistics { get; }
    public PickingSimulationViewModel Picking { get; }
    public PathSimulationViewModel PathSimulation { get; }
    public bool IsSimulationActive => Picking.IsActive || PathSimulation.IsActive;
    public bool HasDocument => _session.CurrentDocument is not null;
    // 确认阶段仍需提交表格的待处理输入，因此此阶段保持编辑器可用。
    public bool IsInteractionEnabled => !_disposed && _state.Kind is OperationKind.Idle or OperationKind.Confirming or OperationKind.Picking or OperationKind.PathFinding or OperationKind.Moving;
    public bool IsEditingEnabled => !_disposed && _state.Kind is OperationKind.Idle or OperationKind.Confirming;
    public string OperationStatusText => _state.Kind switch
    {
        OperationKind.Loading => "正在打开，请稍候…",
        OperationKind.Saving => "正在保存，请稍候…",
        OperationKind.Exporting => "正在导出，请稍候…",
        OperationKind.Picking => "模拟挑料中（可暂停或结束）",
        OperationKind.PathFinding => "正在规划路径（可结束）",
        OperationKind.Moving => "模拟路径中（可暂停或结束）",
        _ => !HasDocument ? "未打开文件" : _session.IsDirty ? "已修改，未保存" : "已保存"
    };

    #endregion

    #region 命令

    public AsyncRelayCommand OpenCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public RelayCommand FitCommand { get; }
    public RelayCommand RotateCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand InvertSelectionCommand { get; }
    public RelayCommand ToggleSidePanelPinCommand { get; }

    #endregion

    #region 方法

    public MainWindowViewModel(IWaferMapSession session, IUserDialogService dialogs, IEditCommitter edits,
        IWaferMapPresenter map, BackgroundExportOperation exportOperation)
    {
        _session = session; _dialogs = dialogs; _map = map; _exportOperation = exportOperation;
        Configuration = new(session, _state, dialogs, edits);
        Editing = new(session, _state, dialogs);
        Search = new(session, _state, map);
        Statistics = new(session);
        Picking = new(session, _state, map, dialogs, Configuration.CommitRules);
        PathSimulation = new(session, _state, map, dialogs, Configuration.CommitRules);
        OpenCommand = new(OpenDialogAsync, () => !_disposed && _state.IsIdle, e => ShowError("打开文件失败", e));
        SaveCommand = new(SaveAsync, () => !_disposed && _state.IsIdle && _session.CanSave, e => ShowError("保存失败", e));
        FitCommand = new(map.Fit, CanUseMap); RotateCommand = new(map.Rotate, CanUseMap);
        ClearCommand = new(ClearSelectionAndSearch, () => !_disposed && _state.IsIdle);
        InvertSelectionCommand = new(InvertSelection, CanUseMap);
        ToggleSidePanelPinCommand = new(() => IsSidePanelPinned = !IsSidePanelPinned, () => IsInteractionEnabled);
        _session.PropertyChanged += OnSessionChanged; _state.PropertyChanged += OnStateChanged;
        Configuration.RulesApplied += OnRulesApplied;
        Configuration.DisplayChanged += OnDisplayChanged;
        Configuration.CategoryVisibilityChanged += OnCategoriesChanged;
        Editing.DocumentEdited += OnDocumentEdited;
        map.SelectionChanged += OnSelection; map.CellHovered += OnHover; map.ViewportChanged += OnViewport;
        InitializeExportCommands();
        if (session.CurrentDocument is not null) RefreshAfterLoad();
        else { ApplyPresentation(); Statistics.UpdateViewport(map.CaptureViewState()); }
    }
    partial void InitializeExportCommands();
    partial void RefreshExportCommands();

    private bool CanUseMap() => !_disposed && _state.IsIdle && HasDocument;
    private void ApplyPresentation()
    {
        _map.ApplyRules(_session.CurrentRules, _session.CategoryVisibility, _session.ActiveProfileName);
        _map.ApplyDisplayOptions(_session.ActiveDisplayOptions);
    }
    /// <summary>
    /// 新文件加载后重置选区和搜索；当前文件的单元格编辑则由 OnDocumentEdited 保留视口。
    /// </summary>
    private void RefreshAfterLoad()
    {
        _map.SetDocument(_session.CurrentDocument!, false);
        Search.Reset(); _session.SetSelection(Array.Empty<int>()); _map.SetSelection(Array.Empty<int>());
        Configuration.Refresh(); Editing.Refresh(); ApplyPresentation();
        Statistics.SetSavedHeaderStatistics(false); RefreshState();
    }
    private void ClearSelectionAndSearch()
    {
        _session.SetSelection(Array.Empty<int>()); _map.SetSelection(Array.Empty<int>()); Search.Clear();
        Editing.Refresh(); Statistics.Refresh();
    }
    private void InvertSelection()
    {
        if (_session.CurrentDocument is not { } document) return;
        // 反选以整张地图单元格为范围，沿用框选包含空位的语义，不依赖当前视口和显示方向。
        var selected = _session.SelectedIndices.ToHashSet();
        var inverse = Enumerable.Range(0, document.CellCount).Where(index => !selected.Contains(index)).ToArray();
        _session.SetSelection(inverse); _map.SetSelection(inverse);
        Editing.Refresh(); Statistics.Refresh();
    }

    /// <summary>
    /// 仅影响序列化结果的规则变更才清除“已重算文件头”的显示标记。
    /// </summary>
    private void OnRulesApplied(object? sender, bool changed)
    {
        if (changed) Statistics.SetSavedHeaderStatistics(false);
        _map.ApplyRules(_session.CurrentRules, _session.CategoryVisibility, _session.ActiveProfileName);
        Search.RefreshMatches(); Editing.Refresh(); Statistics.Refresh(); RefreshState();
    }
    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        ApplyPresentation(); Picking.RefreshDisplay(); PathSimulation.RefreshDisplay();
    }
    private void OnCategoriesChanged(object? sender, EventArgs e)
    {
        _map.ApplyRules(_session.CurrentRules, _session.CategoryVisibility, _session.ActiveProfileName);
        Statistics.Refresh();
    }
    private void OnDocumentEdited(object? sender, EventArgs e)
    {
        _map.SetDocument(_session.CurrentDocument!, true);
        _map.ApplyRules(_session.CurrentRules, _session.CategoryVisibility, _session.ActiveProfileName);
        Search.RefreshMatches(); Configuration.Refresh(); Statistics.SetSavedHeaderStatistics(false); RefreshState();
    }
    private void OnSelection(object? sender, IReadOnlyList<int> indices)
    {
        if (IsSimulationActive)
        {
            // 模拟仍允许平移和缩放；忽略点击/框选时也恢复视图，避免后续编辑使用不同选区。
            _map.SetSelection(_session.SelectedIndices);
            return;
        }
        if (!_state.IsIdle) return;
        _session.SetSelection(indices); _map.SetSelection(indices); Editing.Refresh(); Statistics.Refresh();
    }
    private void OnHover(object? sender, CellHoverInfo info) => Statistics.UpdateHover(info);
    private void OnViewport(object? sender, MapViewState view)
    {
        Statistics.UpdateViewport(view); Picking.RefreshDisplay(); PathSimulation.RefreshDisplay();
    }
    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e) { Statistics.Refresh(); RefreshState(); }
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e) => RefreshState();

    private void RefreshState()
    {
        RaisePropertyChanged(nameof(HasDocument)); RaisePropertyChanged(nameof(IsInteractionEnabled)); RaisePropertyChanged(nameof(IsEditingEnabled)); RaisePropertyChanged(nameof(OperationStatusText));
        RaisePropertyChanged(nameof(IsSimulationActive));
        OpenCommand.NotifyCanExecuteChanged(); SaveCommand.NotifyCanExecuteChanged(); FitCommand.NotifyCanExecuteChanged();
        RotateCommand.NotifyCanExecuteChanged(); ClearCommand.NotifyCanExecuteChanged(); RefreshExportCommands();
        InvertSelectionCommand.NotifyCanExecuteChanged();
        ToggleSidePanelPinCommand.NotifyCanExecuteChanged();
    }
    private void ShowError(string title, Exception error) => _dialogs.ShowError(title, error.Message);

    /// <summary>
    /// 解除共享会话和地图事件，并释放子视图模型；地图适配器由窗口负责释放。
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _session.PropertyChanged -= OnSessionChanged; _state.PropertyChanged -= OnStateChanged;
        Configuration.RulesApplied -= OnRulesApplied; Configuration.DisplayChanged -= OnDisplayChanged;
        Configuration.CategoryVisibilityChanged -= OnCategoriesChanged; Editing.DocumentEdited -= OnDocumentEdited;
        _map.SelectionChanged -= OnSelection; _map.CellHovered -= OnHover; _map.ViewportChanged -= OnViewport;
        Picking.Dispose(); PathSimulation.Dispose(); Configuration.Dispose(); Editing.Dispose(); Search.Dispose();
        RefreshState();
    }

    #endregion
}
