using System.ComponentModel;
using Main.Infrastructure;
using Main.Presentation;
using Main.Services;
using WaferMap.Abstractions;
using WaferMap.Models;
using WaferMap.Services;
using WaferMap.Interaction;
namespace Main.ViewModels;

/// <summary>管理 UI 线程上的模拟节拍和本轮路径；进度独立于地图内容和搜索状态。</summary>
internal sealed class PickingSimulationViewModel : ObservableObject, IDisposable
{
    public PickingSimulationViewModel(IWaferMapSession session, OperationState state, IWaferMapPresenter map,
        IUserDialogService dialogs, Func<bool> commitRules)
    {
        _session = session; _state = state; _map = map; _dialogs = dialogs; _commitRules = commitRules;
        _clock = new SimulationClock(OnElapsed);
        StartCommand = new RelayCommand(Start, CanStart);
        PauseCommand = new RelayCommand(Pause, CanPause);
        ResumeCommand = new RelayCommand(Resume, CanResume);
        EndCommand = new RelayCommand(End, CanEnd);
        ResetCommand = new RelayCommand(Reset, CanReset);
        SetFirstCellCommand = new RelayCommand(SetFirstCell, CanSetFirstCell);
        UseAutomaticFirstCommand = new RelayCommand(UseAutomaticFirst, CanUseAutomaticFirst);
        _session.PropertyChanged += OnSessionChanged; _state.PropertyChanged += OnStateChanged;
        RefreshBins();
    }

    #region 属性
    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IWaferMapPresenter _map;
    private readonly IUserDialogService _dialogs;
    private readonly Func<bool> _commitRules;
    private readonly SimulationClock _clock;
    private TimeSpan _pickInterval;
    private IDisposable? _lease;
    private WaferMapDocument? _source;
    private IReadOnlyList<int> _path = Array.Empty<int>();
    private IReadOnlyList<int> _scanPath = Array.Empty<int>();
    private IReadOnlyList<PickingStep> _steps = Array.Empty<PickingStep>();
    private int _completedSteps;
    private PickingAxis _axis;
    private PickingCorner _corner;
    private string _intervalText = "200";
    private string _status = "待开始";
    private int _picked;
    private int? _manualFirst;
    private bool _autoCenter = true;
    private bool _disposed;
    private RotationAngle _pathRotation;
    private bool _pathInvertX, _pathInvertY;
    public IReadOnlyList<PickingBinChoice> Bins { get; private set; } = Array.Empty<PickingBinChoice>();
    public PickingAxis Axis { get => _axis; set { if (CanConfigure && SetProperty(ref _axis, value)) Preview(true); } }
    public PickingCorner Corner { get => _corner; set { if (CanConfigure && SetProperty(ref _corner, value)) Preview(true); } }
    public int AxisIndex { get => (int)Axis; set { if (value is >= 0 and <= 1) Axis = (PickingAxis)value; } }
    public int CornerIndex { get => (int)Corner; set { if (value is >= 0 and <= 3) Corner = (PickingCorner)value; } }
    public string IntervalText { get => _intervalText; set { if (CanConfigure && SetProperty(ref _intervalText, value)) Notify(); } }
    /// <summary>只控制视野跟随，不改变路径和进度；运行或暂停时均可切换。</summary>
    public bool AutoCenter
    {
        get => _autoCenter;
        set
        {
            if (_disposed || !SetProperty(ref _autoCenter, value)) return;
            // 重新启用时立即定位当前待挑芯片，暂停期间也不必等待下一次节拍。
            if (value && CurrentStep is { } step) _map.CenterOnCell(step.CellIndex);
        }
    }
    public bool IsActive => _lease is not null;
    public bool CanConfigure => !_disposed && _state.IsIdle;
    public int TotalCount => _path.Count;
    public int PickedCount => _picked;
    public int RemainingCount => TotalCount - PickedCount;
    public double Progress => TotalCount == 0 ? 0 : 100d * PickedCount / TotalCount;
    public string StatusText => _status;
    public string CountsText => $"已挑 {PickedCount:N0} / 总计 {TotalCount:N0}，剩余 {RemainingCount:N0}";
    public string FirstCellText => _path.Count > 0 ? Describe(_path[0]) : "无可挑芯片";
    public string FirstModeText => _manualFirst is null ? "自动起点" : "自定义起点（仅挑此位置及后续芯片）";
    private PickingStep? CurrentStep => IsActive && _completedSteps < _steps.Count ? _steps[_completedSteps] : null;
    public string CurrentCellText => CurrentStep is { } step
        ? $"{(step.IsPick ? "待挑料" : "移动经过（不挑料）")} | {Describe(step.CellIndex)}" : "无待挑芯片";
    public string ValidationText => _session.CurrentDocument is null ? "请先打开地图。"
        : !TryInterval(out _) ? "模拟间隔必须为 20～10000 毫秒的整数。"
        : _manualFirst is not null && _path.Count == 0 ? "设置的首颗不在当前勾选的 Bin 中，请重新设置或恢复自动起点。"
        : _path.Count == 0 ? "请勾选至少一个有芯片的 Bin（无芯片位置不参与）。" : "";
    #endregion

    #region 命令
    public RelayCommand StartCommand { get; }
    public RelayCommand PauseCommand { get; }
    public RelayCommand ResumeCommand { get; }
    public RelayCommand EndCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand SetFirstCellCommand { get; }
    public RelayCommand UseAutomaticFirstCommand { get; }
    #endregion

    #region 方法
    private bool CanStart() => CanConfigure && ValidationText.Length == 0;
    private bool CanPause() => !_disposed && IsActive && _status == "运行中";
    private bool CanResume() => !_disposed && IsActive && _status == "已暂停";
    private bool CanEnd() => !_disposed && IsActive;
    private bool CanReset() => CanConfigure && _source is not null;
    private bool CanUseAutomaticFirst() => CanConfigure && _manualFirst is not null;
    private void Pause() { _clock.Pause(); _status = "已暂停"; Notify(); }
    private void Resume() { _status = "运行中"; _clock.Resume(); Notify(); }
    private void End() => Finish("已结束");
    // 复用新一轮预览的清理流程，只重置模拟覆盖与进度，不修改 Bin 或扫描设置。
    private void Reset() => Preview(true);
    private void SetFirstCell() { _manualFirst = _session.SelectedIndices[0]; Preview(true); }
    private void UseAutomaticFirst() { _manualFirst = null; Preview(true); }

    private bool TryInterval(out int interval) => int.TryParse(IntervalText, out interval) && interval is >= 20 and <= 10000;
    private bool CanSetFirstCell()
    {
        if (!CanConfigure || _source is null || _session.SelectedIndices.Count != 1) return false;
        var index = _session.SelectedIndices[0];
        var symbol = _source.Symbols[_source.CellSymbolIds.Span[index]];
        return Bins.Any(bin => bin.IsSelected && bin.Symbol == symbol);
    }
    private string Describe(int index)
    {
        if (_source is null) return "";
        var x = index % _source.Width;
        var y = index / _source.Width;
        var display = RotationMath.ToDisplay(x, y, _source.Width, _source.Height, _pathRotation, _pathInvertX, _pathInvertY);
        return $"显示 X: {display.X}  Y: {display.Y}  | 原始 X: {x}  Y: {y}  Bin: {_source.Symbols[_source.CellSymbolIds.Span[index]]}";
    }

    /// <summary>方向变换后重算预览；平移和缩放不改变扫描顺序，不清除结束进度。</summary>
    public void RefreshDisplay()
    {
        if (_disposed || IsActive) return;
        var view = _map.CaptureViewState();
        if (view.Rotation != _pathRotation || view.InvertX != _pathInvertX || view.InvertY != _pathInvertY) Preview(true);
    }

    private void Start()
    {
        var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        try
        {
            if (!_commitRules()) return;
            Preview(true);
            if (ValidationText.Length != 0 || !TryInterval(out var interval)) return;
            // 先完整验证连通性再显示进度，避免执行到一半才发现下一段只能跨空区跳转。
            _steps = PickingPathService.BuildSteps(_source!, _session.CurrentRules, _scanPath, Axis, Corner,
                _pathRotation, _pathInvertX, _pathInvertY);
            _path = _steps.Where(step => step.IsPick).Select(step => step.CellIndex).ToArray();
            _lease = lease; lease = null;
            _picked = 0; _completedSteps = 0; _status = "运行中";
            _state.SetPhase(OperationKind.Picking);
            _map.BeginPicking(_path);
            _map.UpdatePicking(0, _steps[0].CellIndex);
            if (AutoCenter) _map.CenterOnCell(_steps[0].CellIndex);
            _pickInterval = TimeSpan.FromMilliseconds(interval);
            Notify(); _clock.Start(interval);
        }
        catch (Exception error)
        {
            Finish("已结束"); _dialogs.ShowError("模拟挑料失败", error.Message);
        }
        finally
        {
            lease?.Dispose();
        }
    }

    /// <summary>单步推进复用同一进度发布流程；暂停后不推进。</summary>
    internal void Advance()
    {
        if (_disposed || !IsActive || _status != "运行中") return;
        PublishProgress(_completedSteps + 1);
    }

    /// <summary>按累计运行时间推进，暂停时间由运行时钟排除，避免 UI 延迟逐颗累积。</summary>
    internal void AdvanceElapsed(TimeSpan runningTime)
    {
        if (_disposed || !IsActive || _status != "运行中") return;
        var due = (int)Math.Min(_steps.Count, runningTime.Ticks / _pickInterval.Ticks);
        if (due > _completedSteps) PublishProgress(due);
    }

    private void PublishProgress(int completedSteps)
    {
        // 移动与挑料均占用一个节拍；延迟补进度时仅统计实际挑料，并只发布最终视图。
        for (var i = _completedSteps; i < completedSteps; i++)
            if (_steps[i].IsPick) _picked++;
        _completedSteps = completedSteps;
        var next = CurrentStep?.CellIndex;
        _map.UpdatePicking(_picked, next);
        if (next is { } index) { if (AutoCenter) _map.CenterOnCell(index); }
        else { Finish("已完成"); return; }
        NotifyProgress();
    }

    private void OnElapsed(TimeSpan elapsed)
    {
        try
        {
            AdvanceElapsed(elapsed);
        }
        catch (Exception error)
        {
            Finish("已结束"); _dialogs.ShowError("模拟挑料失败", error.Message);
        }
    }

    private void Finish(string status)
    {
        _clock.Pause(); _status = status;
        var lease = _lease; _lease = null;
        lease?.Dispose(); Notify();
    }

    private void OnBinChanged(object? sender, PropertyChangedEventArgs e) { if (!IsActive) Preview(true); }
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e) => Notify();
    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 文档通知早于其规则发布，等待规则行更新后再采用该文件的最终 Pass 定义。
        if (!IsActive && e.PropertyName == nameof(IWaferMapSession.RuleRows)) RefreshBins();
        if (e.PropertyName == nameof(IWaferMapSession.SelectionStatistics)) SetFirstCellCommand.NotifyCanExecuteChanged();
    }

    private void RefreshBins()
    {
        var changedDocument = !ReferenceEquals(_source, _session.CurrentDocument);
        var selected = Bins.Where(bin => bin.IsSelected).Select(bin => bin.Symbol).ToHashSet(StringComparer.Ordinal);
        foreach (var bin in Bins) bin.PropertyChanged -= OnBinChanged;
        _source = _session.CurrentDocument;
        Bins = (_source?.Symbols ?? Array.Empty<string>()).Select(symbol => _session.CurrentRules.GetRule(symbol))
            .Where(rule => rule.Category != BinCategory.NoDie).OrderBy(rule => rule.Symbol, StringComparer.Ordinal)
            .Select(rule => new PickingBinChoice(rule.Symbol, $"{rule.Symbol} | {rule.Category} | {rule.DisplayName}",
                changedDocument ? rule.Category == BinCategory.Pass : selected.Contains(rule.Symbol))).ToArray();
        foreach (var bin in Bins) bin.PropertyChanged += OnBinChanged;
        if (changedDocument) { _manualFirst = null; _map.ClearPicking(); _picked = 0; _status = "待开始"; }
        RaisePropertyChanged(nameof(Bins)); Preview(changedDocument);
    }

    private void Preview(bool reset = false)
    {
        if (IsActive) return;
        var view = _map.CaptureViewState();
        var orientationChanged = view.Rotation != _pathRotation || view.InvertX != _pathInvertX || view.InvertY != _pathInvertY;
        _pathRotation = view.Rotation; _pathInvertX = view.InvertX; _pathInvertY = view.InvertY;
        var path = _source is null ? Array.Empty<int>() : PickingPathService.Build(_source, _session.CurrentRules,
            Bins.Where(bin => bin.IsSelected).Select(bin => bin.Symbol), Axis, Corner, _pathRotation, _pathInvertX, _pathInvertY);
        if (_manualFirst is { } first)
        {
            // 保留同一实际芯片作为起点，旋转、镜像后仍按显示路径截取后缀，不回绕到前面的芯片。
            var position = Array.IndexOf(path.ToArray(), first);
            path = position < 0 ? Array.Empty<int>() : path.Skip(position).ToArray();
        }
        // 无变化的规则提交也会重建绑定行；路径未变时保留已结束的查看进度。
        if (reset || orientationChanged || !_scanPath.SequenceEqual(path))
        {
            _scanPath = path; _path = path; _steps = Array.Empty<PickingStep>();
            _picked = 0; _completedSteps = 0; _status = "待开始"; _map.ClearPicking();
        }
        Notify();
    }

    private void Notify()
    {
        foreach (var name in new[] { nameof(CanConfigure), nameof(IsActive), nameof(TotalCount), nameof(PickedCount), nameof(RemainingCount),
            nameof(Progress), nameof(StatusText), nameof(CountsText), nameof(FirstCellText), nameof(CurrentCellText), nameof(ValidationText), nameof(AxisIndex), nameof(CornerIndex) }) RaisePropertyChanged(name);
        StartCommand.NotifyCanExecuteChanged(); PauseCommand.NotifyCanExecuteChanged(); ResumeCommand.NotifyCanExecuteChanged(); EndCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
        RaisePropertyChanged(nameof(FirstModeText));
        SetFirstCellCommand.NotifyCanExecuteChanged(); UseAutomaticFirstCommand.NotifyCanExecuteChanged();
    }

    private void NotifyProgress()
    {
        // 高频节拍只更新进度和当前芯片；配置及命令的可用状态在开始、暂停、结束时更新。
        RaisePropertyChanged(nameof(PickedCount)); RaisePropertyChanged(nameof(RemainingCount));
        RaisePropertyChanged(nameof(Progress)); RaisePropertyChanged(nameof(CountsText)); RaisePropertyChanged(nameof(CurrentCellText));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true; _clock.Dispose();
        _session.PropertyChanged -= OnSessionChanged; _state.PropertyChanged -= OnStateChanged;
        foreach (var bin in Bins) bin.PropertyChanged -= OnBinChanged;
        var lease = _lease; _lease = null; lease?.Dispose();
        Notify();
    }
    #endregion
}
