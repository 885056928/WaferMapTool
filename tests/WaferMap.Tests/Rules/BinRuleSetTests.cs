using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Rules;

public sealed class BinRuleSetTests
{
    private static string SamplePath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/KQ06005_04.txt"));

    [Fact]
    public void MergeDiscoveredSymbols_CreatesDefaultCategories()
    {
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(new[] { ".", "$", "K", "F2" });

        Assert.Equal(BinCategory.NoDie, rules.GetRule(".").Category);
        Assert.Equal(BinCategory.Pass, rules.GetRule("$").Category);
        Assert.Equal(BinCategory.Fail, rules.GetRule("K").Category);
        Assert.Equal(BinCategory.Fail, rules.GetRule("F2").Category);
    }

    [Fact]
    public void GetRule_UndiscoveredSymbol_UsesRawCodeAsFailRule()
    {
        var rule = BinRuleSet.CreateDefault().GetRule("F2");

        Assert.Equal("F2", rule.Symbol);
        Assert.Equal("F2", rule.DisplayName);
        Assert.Equal(BinCategory.Fail, rule.Category);
    }

    [Fact]
    public void MergeDiscoveredSymbols_PreservesExistingConfiguration()
    {
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(new[] { "K" });
        rules.ReplaceRules(new[]
        {
            new BinRule
            {
                Symbol = "K",
                Category = BinCategory.Custom,
                DisplayName = "Metal short",
                ColorHex = "#123456"
            }
        });

        rules.MergeDiscoveredSymbols(new[] { "K", "L" });

        Assert.Equal(BinCategory.Custom, rules.GetRule("K").Category);
        Assert.Equal("Metal short", rules.GetRule("K").DisplayName);
        Assert.Equal(BinCategory.Fail, rules.GetRule("L").Category);
    }

    [Fact]
    public void Calculate_Sample_RecomputesActualCounts()
    {
        var document = new TextWaferMapParser().Parse(File.ReadAllText(SamplePath));
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var stats = WaferMapStatisticsCalculator.Calculate(document, rules);

        Assert.Equal(7749, stats.TotalCells);
        Assert.Equal(1538, stats.NoDieCount);
        Assert.Equal(6211, stats.HasDieCount);
        Assert.Equal(5580, stats.PassCount);
        Assert.Equal(631, stats.FailCount);
        Assert.Equal(146, stats.BinCounts["K"]);
    }

    [Fact]
    public void Calculate_SelectedIndices_UsesOnlySelection()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ K .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var stats = WaferMapStatisticsCalculator.Calculate(document, rules, new[] { 0, 1 });

        Assert.Equal(2, stats.TotalCells);
        Assert.Equal(1, stats.PassCount);
        Assert.Equal(1, stats.FailCount);
        Assert.Equal(0, stats.NoDieCount);
    }

    [Fact]
    public void Calculate_RespectsIncludeInStatistics()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ K .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);
        rules.ReplaceRules(new[]
        {
            new BinRule { Symbol = "$", Category = BinCategory.Pass },
            new BinRule
            {
                Symbol = "K",
                Category = BinCategory.Fail,
                IncludeInStatistics = false
            },
            new BinRule { Symbol = ".", Category = BinCategory.NoDie }
        });

        var stats = WaferMapStatisticsCalculator.Calculate(document, rules);

        Assert.Equal(2, stats.TotalCells);
        Assert.Equal(1, stats.PassCount);
        Assert.Equal(0, stats.FailCount);
        Assert.False(stats.BinCounts.ContainsKey("K"));
    }

    [Fact]
    public void Calculate_CustomCategory_IsCountedSeparately()
    {
        var document = new TextWaferMapParser().Parse("X : 2\nY : 1\n\n$ T\n");
        var rules = BinRuleSet.CreateDefault().ReplaceRules(new[]
        {
            new BinRule { Symbol = "$", Category = BinCategory.Pass },
            new BinRule { Symbol = "T", Category = BinCategory.Custom }
        });

        var stats = WaferMapStatisticsCalculator.Calculate(document, rules);

        Assert.Equal(2, stats.TotalCells);
        Assert.Equal(2, stats.HasDieCount);
        Assert.Equal(1, stats.PassCount);
        Assert.Equal(0, stats.FailCount);
        Assert.Equal(1, stats.CustomCount);
    }
}
