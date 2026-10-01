using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapStatisticsCalculator
{
    public static WaferMapStatistics Calculate(
        WaferMapDocument document,
        BinRuleSet rules,
        IReadOnlyCollection<int>? selectedIndices = null)
        => CalculateCore(
            document,
            rules,
            selectedIndices,
            cellFilter: null,
            countAllCells: selectedIndices is not null,
            countCategoriesRegardlessOfInclusion: false);

    public static WaferMapStatistics CalculateFiltered(
        WaferMapDocument document,
        BinRuleSet rules,
        Func<BinRule, bool> cellFilter)
    {
        ArgumentNullException.ThrowIfNull(cellFilter);
        return CalculateCore(
            document,
            rules,
            selectedIndices: null,
            cellFilter,
            countAllCells: true,
            countCategoriesRegardlessOfInclusion: true);
    }

    private static WaferMapStatistics CalculateCore(
        WaferMapDocument document,
        BinRuleSet rules,
        IReadOnlyCollection<int>? selectedIndices,
        Func<BinRule, bool>? cellFilter,
        bool countAllCells,
        bool countCategoriesRegardlessOfInclusion)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var binCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var total = 0;
        var includedTotal = 0;
        var noDie = 0;
        var pass = 0;
        var fail = 0;
        var custom = 0;
        var excludedFromYield = 0;
        var excludedPass = 0;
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

            if (!countAllCells && !rule.IncludeInStatistics)
            {
                continue;
            }

            total++;
            binCounts[symbol] = binCounts.GetValueOrDefault(symbol) + 1;

            if (rule.IncludeInStatistics)
            {
                includedTotal++;
            }

            if (!countCategoriesRegardlessOfInclusion && !rule.IncludeInStatistics)
            {
                continue;
            }

            // 空芯片已由 noDie 排除，不能再次扣减良率分母。
            if (rule.ExcludeFromYield && rule.Category != BinCategory.NoDie)
            {
                excludedFromYield++;
            }

            switch (rule.Category)
            {
                case BinCategory.NoDie:
                    noDie++;
                    break;
                case BinCategory.Pass:
                    pass++;
                    // 分类总数保留，只有良率分子排除不参与计算的 Pass 芯片。
                    if (rule.ExcludeFromYield) excludedPass++;
                    break;
                case BinCategory.Custom:
                    custom++;
                    break;
                default:
                    fail++;
                    break;
            }
        }

        var categoryTotal = countCategoriesRegardlessOfInclusion ? total : includedTotal;
        return new WaferMapStatistics(
            total,
            noDie,
            Math.Max(0, categoryTotal - noDie - excludedFromYield),
            pass,
            fail,
            custom,
            binCounts)
        {
            StatisticsIncludedCells = includedTotal,
            ExcludedPassCount = excludedPass
        };
    }
}
