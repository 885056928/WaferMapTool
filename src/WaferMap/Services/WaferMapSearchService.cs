using System.Text.RegularExpressions;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static partial class WaferMapSearchService
{
    [GeneratedRegex(@"^\s*(\d+)\s*[,;]\s*(\d+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CoordinateRegex();

    public static IReadOnlyList<int> Search(
        WaferMapDocument document,
        BinRuleSet rules,
        string query)
    {
        var value = query.Trim();
        if (value.Length == 0)
        {
            return Array.Empty<int>();
        }

        var coordinateMatch = CoordinateRegex().Match(value);
        if (coordinateMatch.Success)
        {
            if (!int.TryParse(coordinateMatch.Groups[1].Value, out var x) ||
                !int.TryParse(coordinateMatch.Groups[2].Value, out var y))
            {
                return Array.Empty<int>();
            }

            if ((uint)x < (uint)document.Width && (uint)y < (uint)document.Height)
            {
                return new[] { document.GetCellIndex(x, y) };
            }

            return Array.Empty<int>();
        }

        var result = new List<int>();
        for (var index = 0; index < document.CellCount; index++)
        {
            var symbol = document.Symbols[document.CellSymbolIds.Span[index]];
            var rule = rules.GetRule(symbol);
            if (string.Equals(symbol, value, StringComparison.OrdinalIgnoreCase) ||
                rule.DisplayName.Contains(value, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(index);
            }
        }

        return result;
    }
}
