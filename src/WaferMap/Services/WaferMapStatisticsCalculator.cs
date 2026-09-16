using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapStatisticsCalculator
{
    public static WaferMapStatistics Calculate(
        WaferMapDocument document,
        BinRuleSet rules,
        IReadOnlyCollection<int>? selectedIndices = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var binCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var total = 0;
        var noDie = 0;
        var pass = 0;
        var fail = 0;
        var custom = 0;
        var ids = document.CellSymbolIds.Span;
        var indices = selectedIndices ?? Enumerable.Range(0, document.CellCount).ToArray();

        foreach (var index in indices)
        {
            if ((uint)index >= (uint)document.CellCount)
            {
                continue;
            }

            var symbol = document.Symbols[ids[index]];
            var rule = rules.GetRule(symbol);
            if (!rule.IncludeInStatistics)
            {
                continue;
            }

            total++;
            binCounts[symbol] = binCounts.GetValueOrDefault(symbol) + 1;

            switch (rule.Category)
            {
                case BinCategory.NoDie:
                    noDie++;
                    break;
                case BinCategory.Pass:
                    pass++;
                    break;
                case BinCategory.Custom:
                    custom++;
                    break;
                default:
                    fail++;
                    break;
            }
        }

        return new WaferMapStatistics(
            total,
            noDie,
            total - noDie,
            pass,
            fail,
            custom,
            binCounts);
    }
}
