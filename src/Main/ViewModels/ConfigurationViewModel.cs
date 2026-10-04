using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Abstractions;
using WaferMap.Models;
using WaferMap.ViewModels;
using ObservableObject = Main.Infrastructure.ObservableObject;
namespace Main.ViewModels;
/// <summary>
/// 配置面板：管理方案、稳定的规则编辑行、显示选项及分类可见性。
/// </summary>
internal sealed class ConfigurationViewModel : ObservableObject, IDisposable
{
    #region 属性

    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IUserDialogService _dialogs;
    private readonly IEditCommitter _edits;
    private bool _refreshing, _applying, _committing;
    private string _profileName = "", _cellGapText = "";
    private IReadOnlyList<BinRuleViewModel> _rows = Array.Empty<BinRuleViewModel>();

    public TextImportViewModel TextImport { get; }
    private string _newBinSymbol = "";
    public string NewBinSymbol { get => _newBinSymbol; set => SetProperty(ref _newBinSymbol, value); }
    public IReadOnlyList<BinRuleViewModel> RuleRows => _rows;
    public IReadOnlyList<LegendItemViewModel> LegendItems => _session.LegendItems;
    public IReadOnlyList<string> ProfileNames => _session.ProfileNames;
    public string ProfileName { get => _profileName; set => SetProperty(ref _profileName, value); }
    public string SelectedProfileName
    {
        get => _session.ActiveProfileName;
        set
        {
            if (!_refreshing && value != _session.ActiveProfileName && !string.IsNullOrWhiteSpace(value))
                Run(() => { var changed = _session.SwitchProfile(value); PublishProfile(changed); });
            RaisePropertyChanged(nameof(SelectedProfileName));
        }
    }
    public string CellGapText { get => _cellGapText; set { if (SetProperty(ref _cellGapText, value)) ApplyDisplay(); } }
    private bool _showGrid;
    public bool ShowGrid { get => _showGrid; set { if (SetProperty(ref _showGrid, value)) ApplyDisplay(); } }
    private bool _showCoordinates;
    public bool ShowCoordinates { get => _showCoordinates; set { if (SetProperty(ref _showCoordinates, value)) ApplyDisplay(); } }
    private bool _showFlat;
    public bool ShowFlat { get => _showFlat; set { if (SetProperty(ref _showFlat, value)) ApplyDisplay(); } }
    private bool _showNoDieCells;
    public bool ShowNoDieCells { get => _showNoDieCells; set { if (SetProperty(ref _showNoDieCells, value)) ApplyDisplay(); } }
    private bool _invertX;
    public bool InvertX { get => _invertX; set { if (SetProperty(ref _invertX, value)) ApplyDisplay(); } }
    private bool _invertY;
    public bool InvertY { get => _invertY; set { if (SetProperty(ref _invertY, value)) ApplyDisplay(); } }
    private bool _visibleNoDie;
    public bool VisibleNoDie { get => _visibleNoDie; set { if (SetProperty(ref _visibleNoDie, value)) ApplyCategory(BinCategory.NoDie, value); } }
    private bool _visiblePass;
    public bool VisiblePass { get => _visiblePass; set { if (SetProperty(ref _visiblePass, value)) ApplyCategory(BinCategory.Pass, value); } }
    private bool _visibleFail;
    public bool VisibleFail { get => _visibleFail; set { if (SetProperty(ref _visibleFail, value)) ApplyCategory(BinCategory.Fail, value); } }
    private bool _visibleCustom;
    public bool VisibleCustom { get => _visibleCustom; set { if (SetProperty(ref _visibleCustom, value)) ApplyCategory(BinCategory.Custom, value); } }

    public event EventHandler<bool>? RulesApplied;
    public event EventHandler? DisplayChanged;
    public event EventHandler? CategoryVisibilityChanged;

    #endregion

    #region 命令

    public RelayCommand AddBinCommand { get; }
    public RelayCommand<BinRuleViewModel> RemoveBinCommand { get; }
    public RelayCommand NewProfileCommand { get; }
    public RelayCommand RenameProfileCommand { get; }
    public RelayCommand DeleteProfileCommand { get; }
    public RelayCommand SaveProfileCommand { get; }
    public RelayCommand ImportProfileCommand { get; }
    public RelayCommand ExportProfileCommand { get; }
    public RelayCommand ResetRulesCommand { get; }
    public RelayCommand<BinRuleViewModel> ChooseColorCommand { get; }
    public RelayCommand<string> ToggleVisibilityCommand { get; }

    #endregion

    #region 方法

    public ConfigurationViewModel(IWaferMapSession session, OperationState state, IUserDialogService dialogs, IEditCommitter edits)
    {
        _session = session; _state = state; _dialogs = dialogs; _edits = edits;
        TextImport = new(session, state, dialogs, CommitRules);
        AddBinCommand = new(() => RunBinChange(() => { _session.AddBinRule(NewBinSymbol.Trim()); NewBinSymbol = ""; }), () => _state.IsIdle);
        RemoveBinCommand = new(row => { if (row is not null) RunBinChange(() => _session.RemoveBinRule(row.Symbol)); }, _ => _state.IsIdle);
        NewProfileCommand = Command(() => PublishProfile(_session.CreateProfile(ProfileName)));
        RenameProfileCommand = Command(() => { _session.RenameActiveProfile(ProfileName); PublishProfile(false); });
        DeleteProfileCommand = Command(() =>
        {
            if (_dialogs.Confirm("删除配置方案", $"确定删除配置方案“{_session.ActiveProfileName}”吗？"))
                PublishProfile(_session.DeleteActiveProfile());
        });
        SaveProfileCommand = Command(() => { _session.SaveProfile(); _dialogs.ShowInformation("保存成功", "规则已保存到应用配置。"); });
        ImportProfileCommand = Command(() =>
        {
            var path = _dialogs.ChooseFile(FilePurpose.ImportProfile);
            if (path is not null) PublishProfile(_session.ImportProfile(path));
        });
        ExportProfileCommand = Command(() =>
        {
            var path = _dialogs.ChooseFile(FilePurpose.ExportProfile, _session.ActiveProfileName + ".json");
            if (path is not null) { _session.ExportProfile(path); _dialogs.ShowInformation("导出成功", $"已导出到：\n{path}"); }
        });
        ResetRulesCommand = Command(() =>
        {
            if (_dialogs.Confirm("恢复默认规则", "恢复默认规则会清除当前规则配置，是否继续？"))
                PublishProfile(_session.ResetRules());
        });
        ChooseColorCommand = new(row => Run(() =>
        {
            var value = _dialogs.ChooseColor(row.ColorHex);
            if (value is not null)
            {
                var current = _rows.FirstOrDefault(r => r.Symbol == row.Symbol);
                if (current is not null) { current.ColorHex = value; ApplyRows(); }
            }
        }), _ => _state.IsIdle);
        ToggleVisibilityCommand = new(symbol =>
        {
            var row = _rows.FirstOrDefault(r => r.Symbol == symbol);
            if (row is not null) row.IsVisible = !row.IsVisible;
        }, _ => _state.IsIdle);
        _session.PropertyChanged += OnSessionChanged;
        _state.PropertyChanged += OnStateChanged;
        Refresh();
    }

    private RelayCommand Command(Action action) => new(() => Run(action), () => _state.IsIdle);
    // 配置命令先提交表格草稿，再执行操作；无论成功与否都从会话回填界面。
    private void Run(Action action)
    {
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        try { if (CommitRules()) action(); }
        catch (Exception error) when (IsConfigurationException(error)) { _dialogs.ShowError("配置操作失败", error.Message); }
        finally { Refresh(); }
    }
    /// <summary>
    /// 先通过视图桥接提交当前单元格，再同步规则；提交失败时调用方应中止后续操作。
    /// </summary>
    public bool CommitRules()
    {
        if (_committing) return true;
        _committing = true;
        try { if (!_edits.TryCommit()) return false; ApplyRows(); return TextImport.CommitOptions(); }
        finally { _committing = false; }
    }
    /// <summary>
    /// 会话应用规则后会重建行集合；保留界面草稿实例并复制到当前会话行，避免输入过程中丢失焦点。
    /// </summary>
    private void ApplyRows()
    {
        if (_applying) return;
        _applying = true;
        try
        {
            // 会话重建规则行时保留界面草稿，避免应用规则打断正在编辑的单元格。
            foreach (var row in _rows)
            {
                var target = _session.RuleRows.FirstOrDefault(r => r.Symbol == row.Symbol);
                if (target is null || ReferenceEquals(target, row)) continue;
                target.Category = row.Category; target.DisplayName = row.DisplayName; target.ColorHex = row.ColorHex;
                target.IsVisible = row.IsVisible; target.IncludeInStatistics = row.IncludeInStatistics;
                target.ExcludeFromYield = row.ExcludeFromYield; target.IsConfirmed = row.IsConfirmed;
            }
            var changed = _session.ApplyRuleChanges();
            RaisePropertyChanged(nameof(LegendItems));
            RulesApplied?.Invoke(this, changed);
        }
        finally { _applying = false; }
    }

    private void RunBinChange(Action action)
    {
        using var lease = _state.TryEnter(OperationKind.Confirming);
        if (lease is null) return;
        try
        {
            if (!_edits.TryCommit()) return;
            ApplyRows(); action(); Refresh(); TextImport.InvalidatePreview(); RulesApplied?.Invoke(this, _session.IsDirty);
        }
        catch (Exception error) when (IsConfigurationException(error)) { _dialogs.ShowError("Bin 操作失败", error.Message); }
    }
    private void OnRowChanged(object? sender, EventArgs e)
    {
        if (_applying || _refreshing || _committing || !_state.IsIdle) return;
        try { ApplyRows(); TextImport.InvalidatePreview(); }
        catch (Exception error) when (IsConfigurationException(error)) { _dialogs.ShowError("配置操作失败", error.Message); }
    }
    private void PublishProfile(bool changed)
    {
        TextImport.RefreshFromProfile(); Refresh(); RulesApplied?.Invoke(this, changed); DisplayChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>
    /// 从会话重新绑定时解除旧行事件；刷新保护标志防止属性回填再次触发配置写入。
    /// </summary>
    public void Refresh()
    {
        if (_applying || _refreshing) return;
        _refreshing = true;
        try
        {
            if (!ReferenceEquals(_rows, _session.RuleRows))
            {
                foreach (var row in _rows) row.Changed -= OnRowChanged;
                _rows = _session.RuleRows;
                foreach (var row in _rows) row.Changed += OnRowChanged;
                RaisePropertyChanged(nameof(RuleRows));
            }
            ProfileName = _session.ActiveProfileName;
            var options = _session.ActiveDisplayOptions;
            ShowGrid = options.ShowGrid;
            ShowCoordinates = options.ShowCoordinates;
            ShowFlat = options.ShowFlat;
            ShowNoDieCells = options.ShowNoDieCells;
            InvertX = options.InvertX;
            InvertY = options.InvertY;
            CellGapText = options.CellGap.ToString("0.###", CultureInfo.InvariantCulture);
            VisibleNoDie = _session.CategoryVisibility.NoDie;
            VisiblePass = _session.CategoryVisibility.Pass;
            VisibleFail = _session.CategoryVisibility.Fail;
            VisibleCustom = _session.CategoryVisibility.Custom;
            RaisePropertyChanged(nameof(ProfileNames)); RaisePropertyChanged(nameof(SelectedProfileName));
            RaisePropertyChanged(nameof(LegendItems));
        }
        finally { _refreshing = false; }
    }

    /// <summary>
    /// 兼容当前区域与固定区域的小数格式；非法输入暂不应用，有效间隙限制在允许范围内。
    /// </summary>
    private void ApplyDisplay()
    {
        if (_refreshing || !_state.IsIdle) return;
        if ((!double.TryParse(CellGapText, NumberStyles.Float, CultureInfo.CurrentCulture, out var gap)
            && !double.TryParse(CellGapText, NumberStyles.Float, CultureInfo.InvariantCulture, out gap)) || !double.IsFinite(gap)) return;
        var options = _session.ActiveDisplayOptions;
        options.ShowGrid = ShowGrid;
        options.ShowCoordinates = ShowCoordinates;
        options.ShowFlat = ShowFlat;
        options.ShowNoDieCells = ShowNoDieCells;
        options.InvertX = InvertX;
        options.InvertY = InvertY;
        options.CellGap = Math.Clamp(gap, 0, 0.95);
        _applying = true;
        try { _session.UpdateActiveDisplayOptions(options); }
        finally { _applying = false; }
        DisplayChanged?.Invoke(this, EventArgs.Empty);
    }
    private void ApplyCategory(BinCategory category, bool value)
    {
        if (_refreshing || !_state.IsIdle) return;
        _session.SetCategoryVisible(category, value);
        RaisePropertyChanged(nameof(LegendItems));
        CategoryVisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IWaferMapSession.RuleRows) or nameof(IWaferMapSession.ProfileNames)) Refresh();
        if (e.PropertyName == nameof(IWaferMapSession.LegendItems)) RaisePropertyChanged(nameof(LegendItems));
    }
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var command in new[] { NewProfileCommand, RenameProfileCommand, DeleteProfileCommand, SaveProfileCommand,
            ImportProfileCommand, ExportProfileCommand, ResetRulesCommand }) command.NotifyCanExecuteChanged();
        ChooseColorCommand.NotifyCanExecuteChanged(); ToggleVisibilityCommand.NotifyCanExecuteChanged();
        AddBinCommand.NotifyCanExecuteChanged(); RemoveBinCommand.NotifyCanExecuteChanged();
    }

    private static bool IsConfigurationException(Exception error) => error is JsonException or IOException
        or UnauthorizedAccessException or InvalidOperationException or ArgumentException;
    public void Dispose()
    {
        foreach (var row in _rows) row.Changed -= OnRowChanged;
        TextImport.Dispose();
        _session.PropertyChanged -= OnSessionChanged; _state.PropertyChanged -= OnStateChanged;
    }

    #endregion
}
