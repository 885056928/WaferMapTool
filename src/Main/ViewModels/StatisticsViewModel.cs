using Main.Infrastructure;
using Main.Presentation;
using WaferMap.Abstractions;
using WaferMap.Models;
namespace Main.ViewModels;
/// <summary>
/// 统计呈现：将会话统计、选区信息、警告和地图状态转换为界面文本。
/// </summary>
internal sealed class StatisticsViewModel : ObservableObject
{
    #region 数据来源与文件头显示状态

    private readonly IWaferMapSession _session;
    private bool _useRecalculatedHeaderStatistics;
    #endregion

    #region 初始化与刷新入口

    public StatisticsViewModel(IWaferMapSession session) { _session = session; Refresh(); }
    public void Refresh() { UpdateSummary(); UpdateSelectionStatisticsText(); SelectionStatus = $"Selection: {_session.SelectedIndices.Count}"; }
    /// <summary>
    /// Classic 格式保存后可显示重算的文件头统计；后续相关编辑会清除此标记。
    /// </summary>
    public void SetSavedHeaderStatistics(bool value) { _useRecalculatedHeaderStatistics = value; Refresh(); }
    public void UpdateViewport(MapViewState state) => ViewportStatus = $"Zoom: {state.Zoom:P0}  Rotation: {(int)state.Rotation}°";
    public void UpdateHover(CellHoverInfo e) => CursorStatus = e.CellIndex is null ? "X: -  Y: -  Bin: -"
        : $"X: {e.X}  Y: {e.Y}  Display: {e.DisplayX},{e.DisplayY}  Bin: {e.Symbol}  {GetCategoryText(e.Category)}  {e.DisplayName}  统计: {(e.IncludeInStatistics ? "是" : "否")}  配置: {DisplayValue(e.ProfileName)}";
    #endregion

    #region 界面文本绑定属性

    private string _FileSummary = string.Empty;
    public string FileSummary { get => _FileSummary; private set => SetProperty(ref _FileSummary, value); }
    private string _HeaderStatistics = string.Empty;
    public string HeaderStatistics { get => _HeaderStatistics; private set => SetProperty(ref _HeaderStatistics, value); }
    private string _ActualStatistics = string.Empty;
    public string ActualStatistics { get => _ActualStatistics; private set => SetProperty(ref _ActualStatistics, value); }
    private string _FilteredStatistics = string.Empty;
    public string FilteredStatistics { get => _FilteredStatistics; private set => SetProperty(ref _FilteredStatistics, value); }
    private string _SelectionStatistics = string.Empty;
    public string SelectionStatistics { get => _SelectionStatistics; private set => SetProperty(ref _SelectionStatistics, value); }
    private string _WarningText = string.Empty;
    public string WarningText { get => _WarningText; private set => SetProperty(ref _WarningText, value); }
    private string _WarningStatus = string.Empty;
    public string WarningStatus { get => _WarningStatus; private set => SetProperty(ref _WarningStatus, value); }
    private string _ViewportStatus = string.Empty;
    public string ViewportStatus { get => _ViewportStatus; private set => SetProperty(ref _ViewportStatus, value); }
    private string _CursorStatus = "X: -  Y: -  Bin: -";
    public string CursorStatus { get => _CursorStatus; private set => SetProperty(ref _CursorStatus, value); }
    private string _SelectionStatus = string.Empty;
    public string SelectionStatus { get => _SelectionStatus; private set => SetProperty(ref _SelectionStatus, value); }
    #endregion

    #region 文件概览与整体统计

    /// <summary>
    /// 分别呈现文件头、实际值及筛选统计，避免把原始文件头值误认为实时结果。
    /// </summary>
    private void UpdateSummary()
    {
        var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(_session.SettingsWarningMessage))
        {
            warnings.Add(_session.SettingsWarningMessage);
        }

        var document = _session.CurrentDocument;
        if (document is null)
        {
            FileSummary = "尚未打开文件。";
            HeaderStatistics = "PASS: -    FAIL: -";
            ActualStatistics = "打开文件后显示矩阵重算结果。";
            FilteredStatistics = "打开文件后显示当前筛选统计。";
            ApplyWarnings(warnings);
            return;
        }

        var metadata = document.Metadata;
        var extraHeaders = metadata.AdditionalHeaders.Count == 0
            ? string.Empty
            : "\n" + string.Join(
                "\n",
                metadata.AdditionalHeaders
                    .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(pair => $"{pair.Key}: {pair.Value}"));

        FileSummary =
            $"格式: {document.Format}\n" +
            $"设备: {DisplayValue(metadata.Device)}\n" +
            $"Lot No: {DisplayValue(metadata.LotNo)}\n" +
            $"Wafer ID: {DisplayValue(metadata.WaferId)}\n" +
            $"Flat Zone: {DisplayValue(metadata.FlatZone)}\n" +
            $"坐标范围: X 0-{document.Width - 1}, Y 0-{document.Height - 1}\n" +
            $"文件: {_session.CurrentFilePath}" +
            extraHeaders;
        var statistics = _session.Statistics;
        var showRecalculatedHeaders =
            _useRecalculatedHeaderStatistics && document.Format == WaferMapFormat.Classic;
        HeaderStatistics = showRecalculatedHeaders
            ? $"PASS: {statistics.PassCount:N0}    FAIL: {statistics.FailCount:N0}"
            : $"PASS: {DisplayCount(metadata.HeaderPass)}    FAIL: {DisplayCount(metadata.HeaderFail)}";
        ActualStatistics =
            $"矩阵位置: {document.CellCount:N0}    纳入统计: {statistics.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义分类: {statistics.CustomCount:N0}\n" +
            $"良率: {statistics.YieldPercent:F2}%";

        var filtered = _session.FilteredStatistics;
        FilteredStatistics =
            $"可见位置: {filtered.TotalCells:N0}    纳入统计: {filtered.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {filtered.NoDieCount:N0}    有芯片: {filtered.HasDieCount:N0}\n" +
            $"Pass: {filtered.PassCount:N0}    Fail: {filtered.FailCount:N0}\n" +
            $"自定义分类: {filtered.CustomCount:N0}\n" +
            $"良率: {filtered.YieldPercent:F2}%";

        if (!showRecalculatedHeaders && metadata.HeaderPass is int headerPass &&
            headerPass != statistics.PassCount)
        {
            warnings.Add($"文件头 PASS={headerPass:N0}，重算 PASS={statistics.PassCount:N0}");
        }

        if (!showRecalculatedHeaders && metadata.HeaderFail is int headerFail &&
            headerFail != statistics.FailCount)
        {
            warnings.Add($"文件头 FAIL={headerFail:N0}，重算 FAIL={statistics.FailCount:N0}");
        }

        var pendingCount = _session.RuleRows.Count(row => !row.IsConfirmed);
        if (pendingCount > 0)
        {
            warnings.Add($"{pendingCount:N0} 个 Bin 符号待确认");
        }

        ApplyWarnings(warnings);
    }

    #endregion

    #region 选区统计

    private void UpdateSelectionStatisticsText()
    {
        var statistics = _session.SelectionStatistics;
        if (statistics.TotalCells == 0)
        {
            SelectionStatistics = "尚未框选单元格。";
            return;
        }

        var binText = statistics.BinCounts.Count == 0
            ? "各 Bin: 无"
            : "各 Bin:\n" + string.Join(
                "\n",
                statistics.BinCounts
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => $"  {pair.Key}: {pair.Value:N0}"));

        SelectionStatistics =
            $"选中总数: {statistics.TotalCells:N0}\n" +
            $"纳入统计: {statistics.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义分类: {statistics.CustomCount:N0}\n" +
            $"选中区域良率: {statistics.YieldPercent:F2}%\n" +
            binText;
    }

    #endregion

    #region 警告呈现与文本格式化

    private void ApplyWarnings(IReadOnlyCollection<string> warnings)
    {
        if (warnings.Count == 0)
        {
            WarningText = string.Empty;
            WarningStatus = "无警告";
            return;
        }

        WarningText = "警告：" + string.Join("；", warnings);
        WarningStatus = string.Join(" | ", warnings);
    }

    private static string GetCategoryText(BinCategory category) => category switch
    {
        BinCategory.NoDie => "无芯片",
        BinCategory.Pass => "Pass",
        BinCategory.Fail => "Fail",
        _ => "自定义"
    };

    private static string DisplayValue(string value)
        => string.IsNullOrWhiteSpace(value) ? "-" : value;

    private static string DisplayCount(int? value)
        => value?.ToString("N0") ?? "-";

    #endregion
}
