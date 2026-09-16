using System.IO;
using System.Text;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class CsvExportService
{
    public static void Export(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation, bool invertX = false, bool invertY = false, BinCategoryVisibility? categoryVisibility = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var builder = new StringBuilder();
        builder.AppendLine("OriginalX,OriginalY,DisplayX,DisplayY,Symbol,Category,DisplayName,IsVisible,IncludeInStatistics");

        for (var y = 0; y < document.Height; y++)
        {
            for (var x = 0; x < document.Width; x++)
            {
                var symbol = document.GetSymbol(x, y);
                var rule = rules.GetRule(symbol);
                var display = RotationMath.ToDisplay(x, y, document.Width, document.Height, rotation, invertX, invertY);

                builder.Append(x).Append(',')
                    .Append(y).Append(',')
                    .Append(display.X).Append(',')
                    .Append(display.Y).Append(',')
                    .Append(Escape(symbol)).Append(',')
                    .Append(rule.Category).Append(',')
                    .Append(Escape(rule.DisplayName ?? string.Empty)).Append(',')
                    .Append(rule.IsVisible && (categoryVisibility?.IsVisible(rule.Category) ?? true)).Append(',')
                    .Append(rule.IncludeInStatistics).AppendLine();
            }
        }

        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Escape(string value)
    {
        if (!value.Contains(',') &&
            !value.Contains('"') &&
            !value.Contains('\r') &&
            !value.Contains('\n'))
        {
            return value;
        }

        return '"' + value.Replace("\"", "\"\"") + '"';
    }
}
