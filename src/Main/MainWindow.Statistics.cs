using WaferMap.Models;

namespace Main;

public partial class MainWindow
{
    private void UpdateViewportStatus()
        => ViewportStatusText.Text = $"Zoom: {MapControl.Viewport.Zoom:P0}  Rotation: {MapControl.RotationText}";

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
            FileSummaryText.Text = "尚未打开文件。";
            HeaderStatisticsText.Text = "PASS: -    FAIL: -";
            ActualStatisticsText.Text = "打开文件后显示矩阵重算结果。";
            FilteredStatisticsText.Text = "打开文件后显示当前筛选统计。";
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

        FileSummaryText.Text =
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
        HeaderStatisticsText.Text = showRecalculatedHeaders
            ? $"PASS: {statistics.PassCount:N0}    FAIL: {statistics.FailCount:N0}"
            : $"PASS: {DisplayCount(metadata.HeaderPass)}    FAIL: {DisplayCount(metadata.HeaderFail)}";
        ActualStatisticsText.Text =
            $"矩阵位置: {document.CellCount:N0}    纳入统计: {statistics.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义分类: {statistics.CustomCount:N0}\n" +
            $"良率: {statistics.YieldPercent:F2}%";

        var filtered = _session.FilteredStatistics;
        FilteredStatisticsText.Text =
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

    private void UpdateSelectionStatisticsText()
    {
        var statistics = _session.SelectionStatistics;
        if (statistics.TotalCells == 0)
        {
            SelectionStatisticsText.Text = "尚未框选单元格。";
            return;
        }

        var binText = statistics.BinCounts.Count == 0
            ? "各 Bin: 无"
            : "各 Bin:\n" + string.Join(
                "\n",
                statistics.BinCounts
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => $"  {pair.Key}: {pair.Value:N0}"));

        SelectionStatisticsText.Text =
            $"选中总数: {statistics.TotalCells:N0}\n" +
            $"纳入统计: {statistics.StatisticsIncludedCells:N0}\n" +
            $"无芯片: {statistics.NoDieCount:N0}    有芯片: {statistics.HasDieCount:N0}\n" +
            $"Pass: {statistics.PassCount:N0}    Fail: {statistics.FailCount:N0}\n" +
            $"自定义分类: {statistics.CustomCount:N0}\n" +
            $"选中区域良率: {statistics.YieldPercent:F2}%\n" +
            binText;
    }

    private void ApplyWarnings(IReadOnlyCollection<string> warnings)
    {
        if (warnings.Count == 0)
        {
            WarningText.Text = string.Empty;
            WarningStatusText.Text = "无警告";
            return;
        }

        WarningText.Text = "警告：" + string.Join("；", warnings);
        WarningStatusText.Text = string.Join(" | ", warnings);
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
}
