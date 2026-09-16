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

    public static BinRuleSet CreateDefault() => new();

    public BinRuleSet ReplaceRules(IEnumerable<BinRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        _rules.Clear();
        foreach (var rule in rules)
        {
            _rules[rule.Symbol] = rule.Clone();
        }

        return this;
    }

    public BinRuleSet MergeDiscoveredSymbols(IEnumerable<string> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);

        var failIndex = _rules.Values.Count(rule => rule.Category == BinCategory.Fail);
        foreach (var symbol in symbols.Distinct(StringComparer.Ordinal))
        {
            if (_rules.ContainsKey(symbol))
            {
                continue;
            }

            var rule = symbol switch
            {
                "." => new BinRule
                {
                    Symbol = ".",
                    Category = BinCategory.NoDie,
                    DisplayName = "No die",
                    ColorHex = "#2A3038"
                },
                "$" => new BinRule
                {
                    Symbol = "$",
                    Category = BinCategory.Pass,
                    DisplayName = "Pass",
                    ColorHex = "#55B96A"
                },
                _ => new BinRule
                {
                    Symbol = symbol,
                    Category = BinCategory.Fail,
                    DisplayName = symbol,
                    ColorHex = FailPalette[failIndex++ % FailPalette.Length]
                }
            };

            _rules[symbol] = rule;
        }

        return this;
    }

    public BinRule GetRule(string symbol)
    {
        if (_rules.TryGetValue(symbol, out var rule))
        {
            return rule;
        }

        return symbol switch
        {
            "." => new BinRule
            {
                Symbol = ".",
                Category = BinCategory.NoDie,
                DisplayName = "No die",
                ColorHex = "#2A3038"
            },
            "$" => new BinRule
            {
                Symbol = "$",
                Category = BinCategory.Pass,
                DisplayName = "Pass",
                ColorHex = "#55B96A"
            },
            _ => new BinRule
            {
                Symbol = symbol,
                Category = BinCategory.Fail,
                DisplayName = symbol
            }
        };
    }

    public BinRuleSet Clone() => new BinRuleSet().ReplaceRules(_rules.Values);
}
