using WaferMap.Models;

namespace WaferMap.Rules;

public sealed class BinRuleSet
{
    private static readonly string[] FailPalette =
    {
        "#E53935", "#FB8C00", "#8E24AA", "#3949AB", "#00ACC1",
        "#7CB342", "#FDD835", "#D81B60", "#6D4C41", "#546E7A",
        "#5E35B1", "#00897B", "#C62828", "#EF6C00", "#AD1457"
    };

    private readonly Dictionary<string, BinRule> _rules = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, BinRule> Rules => _rules;
    public int Revision { get; private set; }

    public static BinRuleSet CreateDefault() => new();

    public BinRuleSet ReplaceRules(IEnumerable<BinRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        _rules.Clear();
        foreach (var rule in rules)
        {
            _rules[rule.Symbol] = rule.Clone();
        }

        Revision++;
        return this;
    }

    public BinRuleSet MergeDiscoveredSymbols(
        IEnumerable<string> symbols,
        WaferMapFormat format = WaferMapFormat.Classic)
    {
        ArgumentNullException.ThrowIfNull(symbols);

        var failIndex = _rules.Values.Count(rule => rule.Category == BinCategory.Fail);
        foreach (var symbol in symbols.Distinct(StringComparer.Ordinal))
        {
            if (_rules.ContainsKey(symbol))
            {
                continue;
            }

            var rule = CreateDefaultRule(symbol, format, failIndex);
            if (rule.Category == BinCategory.Fail)
            {
                failIndex++;
            }

            _rules[symbol] = rule;
        }

        Revision++;
        return this;
    }

    public BinRule GetRule(string symbol)
    {
        if (_rules.TryGetValue(symbol, out var rule))
        {
            return rule;
        }

        return CreateDefaultRule(symbol);
    }

    public BinRuleSet Clone() => new BinRuleSet().ReplaceRules(_rules.Values);

    public static bool HasSameSerializationSemantics(BinRuleSet left, BinRuleSet right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (left._rules.Count != right._rules.Count)
        {
            return false;
        }

        foreach (var pair in left._rules)
        {
            if (!right._rules.TryGetValue(pair.Key, out var other) ||
                pair.Value.Category != other.Category ||
                pair.Value.IncludeInStatistics != other.IncludeInStatistics ||
                pair.Value.ExcludeFromYield != other.ExcludeFromYield)
            {
                return false;
            }
        }

        return true;
    }

    private static BinRule CreateDefaultRule(
        string symbol,
        WaferMapFormat format = WaferMapFormat.Classic,
        int failColorIndex = 0)
    {
        if (format == WaferMapFormat.RowData)
        {
            return symbol switch
            {
                "___" or "." => new BinRule
                {
                    Symbol = symbol,
                    Category = BinCategory.NoDie,
                    DisplayName = "无芯片",
                    ColorHex = "#2A3038",
                    IsConfirmed = true
                },
                "001" => new BinRule
                {
                    Symbol = symbol,
                    Category = BinCategory.Pass,
                    DisplayName = "Pass",
                    ColorHex = "#55B96A",
                    IsConfirmed = true
                },
                "$$$" => new BinRule
                {
                    Symbol = symbol,
                    Category = BinCategory.Custom,
                    DisplayName = "已挑芯片",
                    ColorHex = "#4C8DFF",
                    ExcludeFromYield = true,
                    IsConfirmed = true
                },
                _ => CreateFailureRule(symbol, failColorIndex)
            };
        }

        return symbol switch
        {
            "." => new BinRule
            {
                Symbol = ".",
                Category = BinCategory.NoDie,
                DisplayName = "No die",
                ColorHex = "#2A3038",
                IsConfirmed = true
            },
            "$" => new BinRule
            {
                Symbol = "$",
                Category = BinCategory.Pass,
                DisplayName = "Pass",
                ColorHex = "#55B96A",
                IsConfirmed = true
            },
            _ => CreateFailureRule(symbol, failColorIndex)
        };
    }

    private static BinRule CreateFailureRule(string symbol, int failColorIndex) => new()
    {
        Symbol = symbol,
        Category = BinCategory.Fail,
        DisplayName = symbol,
        ColorHex = FailPalette[failColorIndex % FailPalette.Length],
        IsConfirmed = false
    };
}
