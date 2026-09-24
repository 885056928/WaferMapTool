using System.IO;
using System.Text;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapWriter
{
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
                ? SerializeRowData(document)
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
                // Best-effort cleanup: never mask the original write/move failure.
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
        builder.AppendLine();
        AppendMatrix(builder, document);
        return builder.ToString();
    }

    private static string SerializeRowData(WaferMapDocument document)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"DEVICE:{document.Metadata.Device}");
        builder.AppendLine($"LOT:{document.Metadata.LotNo}");
        builder.AppendLine($"WAFER:{document.Metadata.WaferId}");
        builder.AppendLine($"FNLOC:{document.Metadata.FlatZone}");
        builder.AppendLine($"ROWCT:{document.Height}");
        builder.AppendLine($"COLCT:{document.Width}");

        foreach (var pair in document.Metadata.AdditionalHeaders
                     .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine($"{pair.Key}:{pair.Value}");
        }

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
