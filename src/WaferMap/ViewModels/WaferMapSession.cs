using System.IO;
using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;

namespace WaferMap.ViewModels;

public sealed class WaferMapSession : ObservableObject
{
    private readonly TextWaferMapParser _parser = new();
    private readonly WaferMapSettingsStore _settingsStore;
    private readonly WaferMapSettings _settings;
    private IReadOnlyList<int> _selectedIndices = Array.Empty<int>();

    private string? _currentFilePath;
    private WaferMapDocument? _currentDocument;
    private BinRuleSet _currentRules = BinRuleSet.CreateDefault();
    private WaferMapStatistics _statistics = WaferMapStatistics.Empty;
    private WaferMapStatistics _selectionStatistics = WaferMapStatistics.Empty;
    private IReadOnlyList<BinRuleViewModel> _ruleRows = Array.Empty<BinRuleViewModel>();
    private IReadOnlyList<LegendItemViewModel> _legendItems = Array.Empty<LegendItemViewModel>();

    public WaferMapSession(string? settingsPath = null)
    {
        _settingsStore = new WaferMapSettingsStore(settingsPath);
        _settings = _settingsStore.Load();
        EnsureActiveProfile();
    }

    public string? CurrentFilePath
    {
        get => _currentFilePath;
        private set => SetProperty(ref _currentFilePath, value);
    }

    public WaferMapDocument? CurrentDocument
    {
        get => _currentDocument;
        private set => SetProperty(ref _currentDocument, value);
    }

    public BinRuleSet CurrentRules
    {
        get => _currentRules;
        private set => SetProperty(ref _currentRules, value);
    }

    public WaferMapStatistics Statistics
    {
        get => _statistics;
        private set => SetProperty(ref _statistics, value);
    }

    public WaferMapStatistics SelectionStatistics
    {
        get => _selectionStatistics;
        private set => SetProperty(ref _selectionStatistics, value);
    }

    public IReadOnlyList<BinRuleViewModel> RuleRows
    {
        get => _ruleRows;
        private set => SetProperty(ref _ruleRows, value);
    }

    public IReadOnlyList<LegendItemViewModel> LegendItems
    {
        get => _legendItems;
        private set => SetProperty(ref _legendItems, value);
    }

    public async Task LoadFileAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var text = await File.ReadAllTextAsync(path);
        var document = await Task.Run(() => _parser.Parse(text));

        var rules = CreateRules(document.Symbols);
        var ruleRows = CreateRuleRows(rules);
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        var legendItems = CreateLegend(document, rules);

        CurrentFilePath = Path.GetFullPath(path);
        CurrentDocument = document;
        CurrentRules = rules;
        RuleRows = ruleRows;
        Statistics = statistics;
        SelectionStatistics = WaferMapStatistics.Empty;
        LegendItems = legendItems;
        _selectedIndices = Array.Empty<int>();
        RaiseAllProperties();
    }

    public void ApplyRuleChanges()
    {
        var rules = BinRuleSet.CreateDefault().ReplaceRules(RuleRows.Select(row => row.ToRule()));
        CurrentRules = rules;
        Statistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules);
        SelectionStatistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules, _selectedIndices);
        LegendItems = CurrentDocument is null
            ? Array.Empty<LegendItemViewModel>()
            : CreateLegend(CurrentDocument, rules);
        RaiseAllProperties();
    }

    public void SetSelection(IReadOnlyList<int> indices)
    {
        ArgumentNullException.ThrowIfNull(indices);

        _selectedIndices = indices.ToArray();
        SelectionStatistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, CurrentRules, _selectedIndices);
        RaisePropertyChanged(nameof(SelectionStatistics));
    }

    public void SaveProfile()
    {
        var profile = CreateCurrentProfile();
        UpsertActiveProfile(profile);
        _settingsStore.Save(_settings);
    }

    public void ImportProfile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var profile = _settingsStore.ImportProfile(path);
        profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Imported" : profile.Name;
        profile.BinRules ??= new List<BinRule>();
        profile.Display ??= new DisplayOptions();

        var existingIndex = _settings.Profiles.FindIndex(candidate =>
            string.Equals(candidate.Name, profile.Name, StringComparison.OrdinalIgnoreCase));
        if (existingIndex >= 0)
        {
            _settings.Profiles[existingIndex] = profile;
        }
        else
        {
            _settings.Profiles.Add(profile);
        }

        _settings.ActiveProfileName = profile.Name;
        UpdateRulesFromActiveProfile();
    }

    public void ExportProfile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _settingsStore.ExportProfile(CreateCurrentProfile(), path);
    }

    public void ResetRules()
    {
        var rules = BinRuleSet.CreateDefault();
        if (CurrentDocument is not null)
        {
            rules.MergeDiscoveredSymbols(CurrentDocument.Symbols);
        }

        UpdateActiveProfileRules(rules);
        _settingsStore.Save(_settings);

        CurrentRules = rules;
        RuleRows = CreateRuleRows(rules);
        Statistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules);
        SelectionStatistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules, _selectedIndices);
        LegendItems = CurrentDocument is null
            ? Array.Empty<LegendItemViewModel>()
            : CreateLegend(CurrentDocument, rules);
        RaiseAllProperties();
    }

    private void UpdateRulesFromActiveProfile()
    {
        var rules = CreateRules(CurrentDocument?.Symbols);
        CurrentRules = rules;
        RuleRows = CreateRuleRows(rules);
        Statistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules);
        SelectionStatistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules, _selectedIndices);
        LegendItems = CurrentDocument is null
            ? Array.Empty<LegendItemViewModel>()
            : CreateLegend(CurrentDocument, rules);
        RaiseAllProperties();
    }

    private BinRuleSet CreateRules(IEnumerable<string>? symbols)
    {
        var profile = ActiveProfile();
        var rules = BinRuleSet.CreateDefault().ReplaceRules(
            (profile.BinRules ?? new List<BinRule>())
                .Where(rule => rule is not null && !string.IsNullOrWhiteSpace(rule.Symbol)));

        if (symbols is not null)
        {
            rules.MergeDiscoveredSymbols(symbols);
        }

        return rules;
    }

    private static IReadOnlyList<BinRuleViewModel> CreateRuleRows(BinRuleSet rules)
        => rules.Rules.Values
            .OrderBy(rule => CategoryOrder(rule.Category))
            .ThenBy(rule => rule.Symbol, StringComparer.Ordinal)
            .Select(rule => new BinRuleViewModel(rule))
            .ToArray();

    private static IReadOnlyList<LegendItemViewModel> CreateLegend(
        WaferMapDocument document,
        BinRuleSet rules)
    {
        var rawCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var symbolIds = document.CellSymbolIds.Span;
        for (var index = 0; index < document.CellCount; index++)
        {
            var symbol = document.Symbols[symbolIds[index]];
            rawCounts[symbol] = rawCounts.GetValueOrDefault(symbol) + 1;
        }

        return document.Symbols
            .Select(symbol =>
            {
                var rule = rules.GetRule(symbol);
                return new LegendItemViewModel
                {
                    Symbol = symbol,
                    DisplayName = rule.DisplayName,
                    ColorHex = rule.ColorHex,
                    Category = rule.Category,
                    Count = rawCounts.GetValueOrDefault(symbol),
                    IsVisible = rule.IsVisible
                };
            })
            .ToArray();
    }

    private WaferMapProfile CreateCurrentProfile()
    {
        var active = ActiveProfile();
        return new WaferMapProfile
        {
            Name = string.IsNullOrWhiteSpace(active.Name) ? "Default" : active.Name,
            Display = active.Display ?? new DisplayOptions(),
            BinRules = CurrentRules.Rules.Values.Select(rule => rule.Clone()).ToList()
        };
    }

    private void UpdateActiveProfileRules(BinRuleSet rules)
    {
        var active = ActiveProfile();
        active.BinRules = rules.Rules.Values.Select(rule => rule.Clone()).ToList();
    }

    private void UpsertActiveProfile(WaferMapProfile profile)
    {
        var existingIndex = _settings.Profiles.FindIndex(candidate =>
            string.Equals(candidate.Name, profile.Name, StringComparison.OrdinalIgnoreCase));
        if (existingIndex >= 0)
        {
            _settings.Profiles[existingIndex] = profile;
        }
        else
        {
            _settings.Profiles.Add(profile);
        }

        _settings.ActiveProfileName = profile.Name;
    }

    private WaferMapProfile ActiveProfile()
    {
        var profile = _settings.Profiles.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, _settings.ActiveProfileName, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            profile = _settings.Profiles[0];
            _settings.ActiveProfileName = profile.Name;
        }

        profile.BinRules ??= new List<BinRule>();
        profile.Display ??= new DisplayOptions();
        return profile;
    }

    private void EnsureActiveProfile()
    {
        if (_settings.Profiles.Count == 0)
        {
            var profile = new WaferMapProfile();
            _settings.ActiveProfileName = profile.Name;
            _settings.Profiles.Add(profile);
        }

        ActiveProfile();
    }

    private void RaiseAllProperties()
    {
        RaisePropertyChanged(nameof(CurrentFilePath));
        RaisePropertyChanged(nameof(CurrentDocument));
        RaisePropertyChanged(nameof(CurrentRules));
        RaisePropertyChanged(nameof(Statistics));
        RaisePropertyChanged(nameof(SelectionStatistics));
        RaisePropertyChanged(nameof(RuleRows));
        RaisePropertyChanged(nameof(LegendItems));
    }

    private static int CategoryOrder(BinCategory category) => category switch
    {
        BinCategory.NoDie => 0,
        BinCategory.Pass => 1,
        BinCategory.Fail => 2,
        _ => 3
    };
}
