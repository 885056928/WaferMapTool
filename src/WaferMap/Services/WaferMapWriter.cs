using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapWriter
{
    internal const string RulesHeader = "WaferMapToolRules";
    public static async Task WriteFileAsync(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var text = await Task.Run(
            () => document.Format == WaferMapFormat.RowData
                ? SerializeRowData(document, rules)
                : SerializeClassic(document, rules),
            cancellationToken);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("Save path has no directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await File.WriteAllTextAsync(
                temporaryPath,
                text,
                new UTF8Encoding(false),
                cancellationToken);
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                // 清理失败保留诊断信息，但不能覆盖真正导致保存失败的写入或移动异常。
                Trace.TraceWarning($"晶圆地图临时文件清理失败：{temporaryPath}。{exception}");
            }
        }
    }

    private static string SerializeClassic(
        WaferMapDocument document,
        BinRuleSet rules)
    {
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        var builder = new StringBuilder();
        builder.AppendLine($"DEVICE    : {document.Metadata.Device}");
        builder.AppendLine($"Lot No    : {document.Metadata.LotNo}");
        builder.AppendLine($"WAFERID   : {document.Metadata.WaferId}");
        builder.AppendLine($"FLAT ZONE : {document.Metadata.FlatZone}");
        builder.AppendLine($"PASS      : {statistics.PassCount}");
        builder.AppendLine($"FAIL      : {statistics.FailCount}");
        builder.AppendLine($"X         : {document.Width}");
        builder.AppendLine($"Y         : {document.Height}");
        // 与 RowData 共用可选规则扩展头，独立重开文件也能还原分类和统计语义。
        builder.AppendLine($"{RulesHeader}:{JsonSerializer.Serialize(document.Symbols.Select(rules.GetRule))}");
        builder.AppendLine();
        AppendMatrix(builder, document);
        return builder.ToString();
    }

    private static string SerializeRowData(WaferMapDocument document, BinRuleSet rules)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"DEVICE:{document.Metadata.Device}");
        builder.AppendLine($"LOT:{document.Metadata.LotNo}");
        builder.AppendLine($"WAFER:{document.Metadata.WaferId}");
        builder.AppendLine($"FNLOC:{document.Metadata.FlatZone}");
        builder.AppendLine($"ROWCT:{document.Height}");
        builder.AppendLine($"COLCT:{document.Width}");
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        builder.AppendLine($"PASS:{statistics.PassCount}");
        builder.AppendLine($"FAIL:{statistics.FailCount}");

        foreach (var pair in document.Metadata.AdditionalHeaders
                     .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (pair.Key.Equals(RulesHeader, StringComparison.OrdinalIgnoreCase)) continue;
            // 客户分类头与当前分类保持一致，其他附加头原样保留。
            if (pair.Key.StartsWith("BinInformation", StringComparison.OrdinalIgnoreCase)
                && rules.Rules.TryGetValue(pair.Key["BinInformation".Length..], out var rule))
            {
                if (rule.Category is BinCategory.Pass or BinCategory.Fail)
                    builder.AppendLine($"{pair.Key}:{rule.Category.ToString().ToUpperInvariant()}");
                continue;
            }
            var summaryKey = pair.Key.Equals("PASS", StringComparison.OrdinalIgnoreCase)
                || pair.Key.Equals("FAIL", StringComparison.OrdinalIgnoreCase)
                || pair.Key.Equals("Total Pass", StringComparison.OrdinalIgnoreCase)
                || pair.Key.Equals("Total Fail", StringComparison.OrdinalIgnoreCase)
                || pair.Key.Equals("Pass Die", StringComparison.OrdinalIgnoreCase);
            builder.AppendLine($"{(summaryKey ? "SourceHeader." : "")}{pair.Key}:{pair.Value}");
        }

        // 扩展头保存逐 Bin 规则，防止重载时旧客户定义覆盖已保存的统计语义。
        builder.AppendLine($"{RulesHeader}:{JsonSerializer.Serialize(document.Symbols.Select(rules.GetRule))}");
        AppendMatrix(builder, document, "RowData:");
        return builder.ToString();
    }

    private static void AppendMatrix(
        StringBuilder builder,
        WaferMapDocument document,
        string? prefix = null)
    {
        for (var y = 0; y < document.Height; y++)
        {
            if (prefix is not null)
            {
                builder.Append(prefix);
            }

            for (var x = 0; x < document.Width; x++)
            {
                if (x > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(document.GetSymbol(x, y));
            }

            builder.AppendLine();
        }
    }
}
