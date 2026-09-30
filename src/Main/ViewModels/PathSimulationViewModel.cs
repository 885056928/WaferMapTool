using System.ComponentModel;
using Main.Infrastructure;
using Main.Presentation;
using Main.Services;
using WaferMap.Abstractions;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Services;

namespace Main.ViewModels;

/// <summary>管理 A/B 设置、A* 规划和路径回放；移动标记不改变地图内容。</summary>
internal sealed class PathSimulationViewModel : ObservableObject, IDisposable
{
    #region 属性
    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IWaferMapPresenter _map;
    private readonly IUserDialogService _dialogs;
    private readonly Func<bool> _commitRules;
    private readonly SimulationClock _clock;
    private IDisposable? _lease;
    private CancellationTokenSource? _searchCancellation;
    private WaferMapDocument? _source;
    private bool[] _passableSymbols = Array.Empty<bool>();
    private IReadOnlyList<int> _path = Array.Empty<int>();
    private int _completed;
    private TimeSpan _interval;
    private string _intervalText = "200";
    private string _status = "待开始";
    private bool _autoCenter = true;
    private bool _unreachable;
    private bool _disposed;
    private RotationAngle _displayRotation;
    private bool _displayInvertX, _displayInvertY;
    public int? AIndex { get; private set; }
    public int? BIndex { get; private set; }
    public string AText => Describe(AIndex);
    public string BText => Describe(BIndex);
    public string CurrentCellText => _path.Count > 0 ? Describe(_path[_completed]) : "尚未规划路径";
    public string IntervalText { get => _intervalText; set { if (CanConfigure && SetProperty(ref _intervalText, value)) Notify(); } }
    public bool AutoCenter
    {
        get => _autoCenter;
        set
        {
            if (_disposed || !SetProperty(ref _autoCenter, value)) return;
            if (value && IsActive && _path.Count > 0) _map.CenterOnCell(_path[_completed]);
        }
    }
    public bool IsActive => _lease is not null;
    public bool CanConfigure => !_disposed && _state.IsIdle;
    public int TotalSteps => Math.Max(0, _path.Count - 1);
    public int CompletedSteps => _completed;
    public int RemainingSteps => TotalSteps - CompletedSteps;
    public double Progress => TotalSteps == 0 ? _status == "已完成" ? 100 : 0 : 100d * CompletedSteps / TotalSteps;
    public string StatusText => _status;
    public string CountsText => $"已走 {CompletedSteps:N0} / 总计 {TotalSteps:N0} 步，剩余 {RemainingSteps:N0} 步";
    public string ValidationText => _source is null ? "请先打开地图。"
        : !EndpointsValid() ? "请分别单选有芯片的位置，设置 A 点和 B 点。"
        : !TryInterval(out _) ? "模拟间隔必须为 20～10000 毫秒的整数。"
        : _unreachable ? "A、B 之间无可达路径，请重新设置端点。" : "";
    #endregion

    #region 命令
    public RelayCommand SetACommand { get; }
    public RelayCommand SetBCommand { get; }
    public AsyncRelayCommand PlanCommand { get; }
    public AsyncRelayCommand StartCommand { get; }
    public RelayCommand PauseCommand { get; }
    public RelayCommand ResumeCommand { get; }
    public RelayCommand EndCommand { get; }
    public RelayCommand ResetCommand { get; }
    #endregion

    #region 方法
    public PathSimulationViewModel(IWaferMapSession session, OperationState state, IWaferMapPresenter map,
        IUserDialogService dialogs, Func<bool> commitRules)
    {
        _session = session; _state = state; _map = map; _dialogs = dialogs; _commitRules = commitRules;
        _clock = new(OnElapsed);
        SetACommand = new(() => SetEndpoint(true), CanSetEndpoint);
        SetBCommand = new(() => SetEndpoint(false), CanSetEndpoint);
        PlanCommand = new(() => PlanAsync(false), () => CanConfigure && EndpointsValid(), ShowError);
        StartCommand = new(() => PlanAsync(true), () => CanConfigure && ValidationText.Length == 0, ShowError);
        PauseCommand = new(() => { _clock.Pause(); _status = "已暂停"; Notify(); }, () => !_disposed && IsActive && _status == "运行中");
        ResumeCommand = new(() => { _status = "运行中"; _clock.Resume(); Notify(); }, () => !_disposed && IsActive && _status == "已暂停");
        EndCommand = new(End, () => !_disposed && IsActive && _status != "正在结束");
        ResetCommand = new(Reset, () => CanConfigure && _source is not null);
        _session.PropertyChanged += OnSessionChanged; _state.PropertyChanged += OnStateChanged;
        RefreshSource();
    }

    private bool TryInterval(out int interval) => int.TryParse(IntervalText, out interval) && interval is >= 20 and <= 10000;
    private bool Passable(int index) => _source is not null && (uint)index < (uint)_source.CellCount
        && _passableSymbols[_source.CellSymbolIds.Span[index]];
    private bool EndpointsValid() => AIndex is { } a && BIndex is { } b && Passable(a) && Passable(b);
    private bool CanSetEndpoint() => CanConfigure && _session.SelectedIndices.Count == 1 && Passable(_session.SelectedIndices[0]);

    private void SetEndpoint(bool start)
    {
        if (start) AIndex = _session.SelectedIndices[0]; else BIndex = _session.SelectedIndices[0];
        _path = Array.Empty<int>(); _unreachable = false; _completed = 0; _status = "待开始";
        _map.SetMovementPath(_path, AIndex, BIndex); Notify();
    }

    private async Task PlanAsync(bool start)
    {
        var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        CancellationTokenSource? cancellation = null;
        try
        {
            if (!_commitRules()) return;
            RefreshSource();
            if (!EndpointsValid() || (start && !TryInterval(out _))) return;
            // 会话和规则只在 UI 线程读取；后台只使用本次文档和规则快照，租约禁止中途编辑。
            var document = _source!; var rules = _session.CurrentRules.Clone();
            var a = AIndex!.Value; var b = BIndex!.Value;
            cancellation = new CancellationTokenSource(); _searchCancellation = cancellation;
            _lease = lease; lease = null; _status = "正在规划";
            _path = Array.Empty<int>(); _completed = 0; _unreachable = false;
            _state.SetPhase(OperationKind.PathFinding);
            _map.SetMovementPath(_path, a, b); Notify();
            var path = await Task.Run(() => AStarPathService.Find(document, rules, a, b, cancellation.Token), cancellation.Token);
            if (_disposed) return;
            cancellation.Token.ThrowIfCancellationRequested();
            _path = path; _unreachable = path.Count == 0;
            _map.SetMovementPath(_path, a, b);
            if (_unreachable) { Finish("待开始"); return; }
            if (!start) { Finish("已规划"); return; }
            _status = "运行中"; _state.SetPhase(OperationKind.Moving);
            if (AutoCenter) _map.CenterOnCell(_path[0]);
            if (TotalSteps == 0) { Finish("已完成"); return; }
            TryInterval(out var interval); _interval = TimeSpan.FromMilliseconds(interval);
            Notify(); _clock.Start(interval);
        }
        catch (OperationCanceledException) when (cancellation?.IsCancellationRequested == true)
        {
            if (!_disposed) Finish("已结束");
        }
        catch (Exception error)
        {
            if (!_disposed) { Finish("已结束"); ShowError(error); }
        }
        finally
        {
            _searchCancellation = null; cancellation?.Dispose(); lease?.Dispose();
        }
    }

    internal void Advance()
    {
        if (_disposed || !IsActive || _status != "运行中") return;
        PublishProgress(_completed + 1);
    }
    internal void AdvanceElapsed(TimeSpan elapsed)
    {
        if (_disposed || !IsActive || _status != "运行中") return;
        var due = (int)Math.Min(TotalSteps, elapsed.Ticks / _interval.Ticks);
        if (due > _completed) PublishProgress(due);
    }
    private void PublishProgress(int completed)
    {
        _completed = completed; _map.UpdateMovementStep(completed);
        if (AutoCenter) _map.CenterOnCell(_path[completed]);
        if (_completed == TotalSteps) { Finish("已完成"); return; }
        NotifyProgress();
    }
    private void OnElapsed(TimeSpan elapsed)
    {
        try { AdvanceElapsed(elapsed); }
        catch (Exception error) { Finish("已结束"); ShowError(error); }
    }
    private void End()
    {
        if (_searchCancellation is { } cancellation && _status == "正在规划")
        {
            // 规划取消后等后台真实退出再释放租约，避免新操作与旧规划的结果发布交错。
            cancellation.Cancel(); _status = "正在结束"; Notify(); return;
        }
        Finish("已结束");
    }
    private void Finish(string status)
    {
        _clock.Pause(); _status = status;
        var lease = _lease; _lease = null; lease?.Dispose(); Notify();
    }
    private void Reset()
    {
        _completed = 0; _status = "待开始"; _unreachable = false;
        _map.SetMovementPath(_path, AIndex, BIndex); Notify();
    }
    private void ShowError(Exception error) => _dialogs.ShowError("模拟路径失败", error.Message);

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsActive && e.PropertyName == nameof(IWaferMapSession.RuleRows)) RefreshSource();
        if (e.PropertyName == nameof(IWaferMapSession.SelectionStatistics)) { SetACommand.NotifyCanExecuteChanged(); SetBCommand.NotifyCanExecuteChanged(); }
    }
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e) => Notify();
    private void RefreshSource()
    {
        var changedDocument = !ReferenceEquals(_source, _session.CurrentDocument);
        _source = _session.CurrentDocument;
        var passable = (_source?.Symbols ?? Array.Empty<string>()).Select(symbol => _session.CurrentRules.GetRule(symbol).Category != BinCategory.NoDie).ToArray();
        if (changedDocument || !_passableSymbols.SequenceEqual(passable))
        {
            if (changedDocument) { AIndex = null; BIndex = null; }
            _passableSymbols = passable; _path = Array.Empty<int>(); _completed = 0; _unreachable = false; _status = "待开始";
            if (changedDocument) _map.ClearMovement();
            else _map.SetMovementPath(_path, AIndex, BIndex);
        }
        Notify();
    }
    private string Describe(int? index)
    {
        if (_source is null || index is not { } cell) return "未设置";
        var x = cell % _source.Width; var y = cell / _source.Width; var view = _map.CaptureViewState();
        var display = RotationMath.ToDisplay(x, y, _source.Width, _source.Height, view.Rotation, view.InvertX, view.InvertY);
        return $"显示 X: {display.X}  Y: {display.Y}  | 原始 X: {x}  Y: {y}";
    }
    public void RefreshDisplay()
    {
        // 八方向通行关系在旋转、镜像后不变，仅更新显示坐标，不清除已有路径及进度。
        if (_disposed) return;
        var view = _map.CaptureViewState();
        if (view.Rotation == _displayRotation && view.InvertX == _displayInvertX && view.InvertY == _displayInvertY) return;
        _displayRotation = view.Rotation; _displayInvertX = view.InvertX; _displayInvertY = view.InvertY;
        RaisePropertyChanged(nameof(AText)); RaisePropertyChanged(nameof(BText)); RaisePropertyChanged(nameof(CurrentCellText));
    }
    private void NotifyProgress()
    {
        RaisePropertyChanged(nameof(CompletedSteps)); RaisePropertyChanged(nameof(RemainingSteps));
        RaisePropertyChanged(nameof(Progress)); RaisePropertyChanged(nameof(CountsText)); RaisePropertyChanged(nameof(CurrentCellText));
    }
    private void Notify()
    {
        foreach (var name in new[] { nameof(AIndex), nameof(BIndex), nameof(AText), nameof(BText), nameof(CanConfigure), nameof(IsActive),
            nameof(TotalSteps), nameof(StatusText), nameof(ValidationText) }) RaisePropertyChanged(name);
        NotifyProgress(); SetACommand.NotifyCanExecuteChanged(); SetBCommand.NotifyCanExecuteChanged();
        PlanCommand.NotifyCanExecuteChanged(); StartCommand.NotifyCanExecuteChanged(); PauseCommand.NotifyCanExecuteChanged();
        ResumeCommand.NotifyCanExecuteChanged(); EndCommand.NotifyCanExecuteChanged(); ResetCommand.NotifyCanExecuteChanged();
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true; _clock.Dispose(); _searchCancellation?.Cancel();
        _session.PropertyChanged -= OnSessionChanged; _state.PropertyChanged -= OnStateChanged;
        var lease = _lease; _lease = null; lease?.Dispose(); Notify();
    }
    #endregion
}
