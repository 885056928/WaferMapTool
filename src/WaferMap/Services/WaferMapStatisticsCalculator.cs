using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapStatisticsCalculator
{
    public static WaferMapStatistics Calculate(
        WaferMapDocument document,
        BinRuleSet rules,
        IReadOnlyCollection<int>? selectedIndices = null)
        => CalculateCore(document, rules, selectedIndices, cellFilter: null);

    public static WaferMapStatistics CalculateFiltered(
        WaferMapDocument document,
        BinRuleSet rules,
        Func<BinRule, bool> cellFilter)
    {
        ArgumentNullException.ThrowIfNull(cellFilter);
        return CalculateCore(document, rules, selectedIndices: null, cellFilter);
    }

    private static WaferMapStatistics CalculateCore(
        WaferMapDocument document,
        BinRuleSet rules,
        IReadOnlyCollection<int>? selectedIndices,
        Func<BinRule, bool>? cellFilter)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var binCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var total = 0;
        var includedTotal = 0;
        var includedDie = 0;
        var noDie = 0;
        var pass = 0;
        var fail = 0;
        var custom = 0;
        var ids = document.CellSymbolIds.Span;
        IEnumerable<int> indices = selectedIndices ?? Enumerable.Range(0, document.CellCount);

        foreach (var index in indices)
        {
            if ((uint)index >= (uint)document.CellCount)
            {
                continue;
            }

            var symbol = document.Symbols[ids[index]];
            var rule = rules.GetRule(symbol);
            if (cellFilter is not null && !cellFilter(rule))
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

            if (!rule.IncludeInStatistics)
            {
                continue;
            }

            includedTotal++;
            if (rule.Category != BinCategory.NoDie)
            {
                includedDie++;
            }
        }

        return new WaferMapStatistics(
            total,
            noDie,
            includedDie,
            pass,
            fail,
            custom,
            binCounts)
        {
            StatisticsIncludedCells = includedTotal
        };
    }
}