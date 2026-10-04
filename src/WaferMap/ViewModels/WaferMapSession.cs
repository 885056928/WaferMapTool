using System.IO;
using System.Text.Json;
using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Abstractions;
using WaferMap.Rules;
using WaferMap.Services;

namespace WaferMap.ViewModels;

public sealed class WaferMapSession : ObservableObject, IWaferMapSession
{
    private readonly TextWaferMapParser _parser = new();
    private readonly WaferMapSettingsStore _settingsStore;
    private readonly WaferMapSettings _settings;
    private IReadOnlyList<int> _selectedIndices = Array.Empty<int>();

    private string? _currentFilePath;
    private WaferMapDocument? _currentDocument;
    private bool _isDirty;
    private BinRuleSet _currentRules = BinRuleSet.CreateDefault();
    private WaferMapStatistics _statistics = WaferMapStatistics.Empty;
    private WaferMapStatistics _filteredStatistics = WaferMapStatistics.Empty;
    private WaferMapStatistics _selectionStatistics = WaferMapStatistics.Empty;
    private IReadOnlyList<BinRuleViewModel> _ruleRows = Array.Empty<BinRuleViewModel>();
    private IReadOnlyList<LegendItemViewModel> _legendItems = Array.Empty<LegendItemViewModel>();

    public WaferMapSession(string? settingsPath = null)
    {
        _settingsStore = new WaferMapSettingsStore(settingsPath);
        _settings = _settingsStore.Load();
        EnsureProfiles();
        SetCurrentRules(ActiveProfileRules());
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

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (SetProperty(ref _isDirty, value))
            {
                RaisePropertyChanged(nameof(CanSave));
            }
        }
    }

    public bool CanSave => CurrentDocument is not null && IsDirty;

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

    public WaferMapStatistics FilteredStatistics
    {
        get => _filteredStatistics;
        private set => SetProperty(ref _filteredStatistics, value);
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

    public IReadOnlyList<string> ProfileNames => _settings.Profiles
        .Select(profile => profile.Name)
        .ToArray();

    public string ActiveProfileName => _settings.ActiveProfileName;
    public IReadOnlyList<int> SelectedIndices => _selectedIndices;
    public DisplayOptions ActiveDisplayOptions => ActiveProfile().Display.Clone();
    public BinCategoryVisibility CategoryVisibility { get; } = new();
    public string? SettingsWarningMessage => _settingsStore.LastLoadWarning;
    public string? SettingsBackupPath => _settingsStore.LastLoadBackupPath;

    public TextImportOptions ActiveTextImportOptions => ActiveProfile().TextImport.Clone();
    public IReadOnlyList<BinRule> ActiveConfiguredBinRules => ActiveProfile().BinRules.Select(rule => rule.Clone()).ToArray();

    public void UpdateActiveTextImportOptions(TextImportOptions options)
    {
        options.Validate();
        // 选择自定义模式代表明确采用规则表中的完整符号集；试解析和正式打开使用同一方案快照。
        if (options.Mode == TextImportMode.Custom) UpdateActiveProfileRules(CurrentRules);
        ActiveProfile().TextImport = options.Clone();
        RaisePropertyChanged(nameof(ActiveTextImportOptions));
    }

    /// <summary>先完成解析、规则恢复和校验，再发布，失败时不会破坏当前未保存地图。</summary>
    public async Task LoadFileAsync(string path)
    {
        var result = await PreviewFileAsync(path, ActiveTextImportOptions, ActiveConfiguredBinRules);
        var rules = BinRuleSet.CreateDefault().ReplaceRules(result.SourceRules);
        CurrentFilePath = Path.GetFullPath(path);
        CurrentDocument = result.Document;
        _selectedIndices = Array.Empty<int>();
        SelectionStatistics = WaferMapStatistics.Empty;
        SetCurrentRules(rules);
        IsDirty = false;
        RaiseAllProperties();
    }

    /// <summary>复用正式加载的准备流程，但不写入会话任何地图状态。</summary>
    public async Task<TextImportResult> PreviewFileAsync(string path, TextImportOptions options,
        IReadOnlyList<BinRule> configuredRules, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var snapshot = options.Clone(); snapshot.Validate();
        var configured = configuredRules.Select(rule => rule.Clone()).ToArray();
        var text = await File.ReadAllTextAsync(path, cancellationToken);
        return await Task.Run(() => _parser.Parse(text, snapshot, configured, cancellationToken), cancellationToken);
    }

    public void AddBinRule(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (symbol.Any(char.IsWhiteSpace)) throw new ArgumentException("Bin 符号不能包含空白。");
        if (CurrentRules.Rules.ContainsKey(symbol)) throw new ArgumentException("Bin 符号已存在。");
        SetCurrentRules(CurrentRules.Clone().ReplaceRules(CurrentRules.Rules.Values.Append(new BinRule { Symbol = symbol, DisplayName = symbol })));
        UpdateActiveProfileRules(CurrentRules);
        if (CurrentDocument is not null) IsDirty = true;
        RaiseAllProperties();
    }

    public void RemoveBinRule(string symbol)
    {
        if (CurrentDocument?.Symbols.Contains(symbol, StringComparer.Ordinal) == true)
            throw new InvalidOperationException("当前地图正在使用此 Bin，不能删除。");
        SetCurrentRules(CurrentRules.Clone().ReplaceRules(CurrentRules.Rules.Values.Where(rule => rule.Symbol != symbol)));
        UpdateActiveProfileRules(CurrentRules);
        if (CurrentDocument is not null) IsDirty = true;
        RaiseAllProperties();
    }

    public bool ChangeSelectedCellsBin(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (symbol.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("Bin symbol cannot contain whitespace.", nameof(symbol));
        }

        if (CurrentDocument is null || _selectedIndices.Count == 0)
        {
            return false;
        }

        var document = CurrentDocument;
        foreach (var index in _selectedIndices)
        {
            if ((uint)index >= (uint)document.CellCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(_selectedIndices),
                    index,
                    "Selected cell index is outside the map.");
            }
        }

        var changesDocument = false;
        foreach (var index in _selectedIndices)
        {
            if (!string.Equals(
                    document.Symbols[document.CellSymbolIds.Span[index]],
                    symbol,
                    StringComparison.Ordinal))
            {
                changesDocument = true;
                break;
            }
        }

        if (!changesDocument)
        {
            return false;
        }

        CurrentDocument = document.WithCellSymbol(_selectedIndices, symbol);
        CurrentRules.MergeDiscoveredSymbols(CurrentDocument.Symbols, CurrentDocument.Format);
        SetCurrentRules(CurrentRules);
        IsDirty = true;
        RaiseAllProperties();
        return true;
    }

    public async Task SaveModifiedAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        if (CurrentDocument is null)
        {
            throw new InvalidOperationException("No wafer map is loaded.");
        }

        await WaferMapWriter.WriteFileAsync(
            path,
            CurrentDocument,
            CurrentRules,
            cancellationToken);

        CurrentFilePath = Path.GetFullPath(path);
        IsDirty = false;
        RaiseAllProperties();
    }

    public bool ApplyRuleChanges()
    {
        var rules = BinRuleSet.CreateDefault().ReplaceRules(RuleRows.Select(row => row.ToRule()));
        var serializationRulesChanged = HasSerializationRuleChanges(rules);
        // 提交没有修改的表格不能将当前文件的推断/来源分类变成客户明确配置。
        var edited = rules.Rules.Count != CurrentRules.Rules.Count || rules.Rules.Values.Any(rule =>
            !CurrentRules.Rules.TryGetValue(rule.Symbol, out var old) || rule.Category != old.Category
            || rule.DisplayName != old.DisplayName || rule.ColorHex != old.ColorHex || rule.IsVisible != old.IsVisible
            || rule.IncludeInStatistics != old.IncludeInStatistics || rule.ExcludeFromYield != old.ExcludeFromYield
            || rule.IsConfirmed != old.IsConfirmed);
        if (edited) UpdateActiveProfileRules(rules);
        SetCurrentRules(rules);
        if (serializationRulesChanged)
        {
            IsDirty = true;
        }

        RaiseAllProperties();
        return serializationRulesChanged;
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

    public void SetCategoryVisible(BinCategory category, bool isVisible)
    {
        if (!CategoryVisibility.SetVisible(category, isVisible))
        {
            return;
        }

        RecalculateFilteredStatistics();
        LegendItems = CurrentDocument is null
            ? Array.Empty<LegendItemViewModel>()
            : CreateLegend(CurrentDocument, CurrentRules);
        RaisePropertyChanged(nameof(FilteredStatistics));
        RaisePropertyChanged(nameof(LegendItems));
    }

    public void UpdateActiveDisplayOptions(DisplayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ActiveProfile().Display = options.Clone();
        RaisePropertyChanged(nameof(ActiveDisplayOptions));
    }

    public bool CreateProfile(string name)
    {
        var normalizedName = NormalizeProfileName(name);
        if (FindProfile(normalizedName) is not null)
        {
            throw new InvalidOperationException($"配置方案“{normalizedName}”已存在。");
        }

        PersistSettingsChange(() =>
        {
            _settings.Profiles.Add(new WaferMapProfile { Name = normalizedName });
            _settings.ActiveProfileName = normalizedName;
        });
        var serializationRulesChanged = RefreshFromActiveProfile();
        RaiseProfileProperties();
        return serializationRulesChanged;
    }

    public void RenameActiveProfile(string name)
    {
        var normalizedName = NormalizeProfileName(name);
        var active = ActiveProfile();
        var collision = FindProfile(normalizedName);
        if (collision is not null && !ReferenceEquals(collision, active))
        {
            throw new InvalidOperationException($"配置方案“{normalizedName}”已存在。");
        }

        PersistSettingsChange(() =>
        {
            active.Name = normalizedName;
            _settings.ActiveProfileName = normalizedName;
        });
        RaiseProfileProperties();
    }

    public bool DeleteActiveProfile()
    {
        if (_settings.Profiles.Count <= 1)
        {
            throw new InvalidOperationException("至少必须保留一个配置方案。");
        }

        var active = ActiveProfile();
        var index = _settings.Profiles.IndexOf(active);
        PersistSettingsChange(() =>
        {
            _settings.Profiles.RemoveAt(index);
            _settings.ActiveProfileName = _settings.Profiles[Math.Clamp(index, 0, _settings.Profiles.Count - 1)].Name;
        });
        var serializationRulesChanged = RefreshFromActiveProfile();
        RaiseProfileProperties();
        return serializationRulesChanged;
    }

    public bool SwitchProfile(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var profile = FindProfile(name)
            ?? throw new InvalidOperationException($"未找到配置方案“{name}”。");
        PersistSettingsChange(() =>
        {
            _settings.ActiveProfileName = profile.Name;
        });
        var serializationRulesChanged = RefreshFromActiveProfile();
        RaiseProfileProperties();
        return serializationRulesChanged;
    }

    public void SaveProfile()
    {
        var profile = CreateCurrentProfile();
        PersistSettingsChange(() =>
        {
            UpsertActiveProfile(profile);
        });
        RaiseProfileProperties();
    }

    public bool ImportProfile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var profile = _settingsStore.ImportProfile(path);
        profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Imported" : profile.Name.Trim();
        profile.Name = MakeUniqueProfileName(profile.Name);
        profile.BinRules ??= new List<BinRule>();
        profile.Display ??= new DisplayOptions();
        profile.TextImport ??= new TextImportOptions();

        PersistSettingsChange(() =>
        {
            _settings.Profiles.Add(profile);
            _settings.ActiveProfileName = profile.Name;
        });
        var serializationRulesChanged = RefreshFromActiveProfile();
        RaiseProfileProperties();
        return serializationRulesChanged;
    }

    public void ExportProfile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _settingsStore.ExportProfile(CreateCurrentProfile(), path);
    }

    public bool ResetRules()
    {
        var rules = BinRuleSet.CreateDefault();
        if (CurrentDocument is not null)
        {
            rules.MergeDiscoveredSymbols(CurrentDocument.Symbols, CurrentDocument.Format);
        }

        var serializationRulesChanged = HasSerializationRuleChanges(rules);
        PersistSettingsChange(() =>
        {
            UpdateActiveProfileRules(rules);
        });
        SetCurrentRules(rules);
        if (serializationRulesChanged)
        {
            IsDirty = true;
        }

        RaiseAllProperties();
        return serializationRulesChanged;
    }

    private void PersistSettingsChange(Action change)
    {
        var activeName = _settings.ActiveProfileName;
        var profiles = _settings.Profiles.ToList();
        var originals = profiles.Select(profile => (Profile: profile, profile.Name, profile.BinRules, profile.Display, profile.TextImport)).ToArray();
        try
        {
            change();
            _settingsStore.Save(_settings);
        }
        catch
        {
            // 写入失败时恢复原对象和列表，保留操作前尚未保存的编辑，并向调用方报告异常。
            foreach (var original in originals)
            {
                original.Profile.Name = original.Name;
                original.Profile.BinRules = original.BinRules;
                original.Profile.Display = original.Display;
                original.Profile.TextImport = original.TextImport;
            }
            _settings.Profiles = profiles;
            _settings.ActiveProfileName = activeName;
            throw;
        }
    }

    private bool RefreshFromActiveProfile()
    {
        var rules = ActiveProfileRules();
        var serializationRulesChanged = HasSerializationRuleChanges(rules);
        SetCurrentRules(rules);
        if (serializationRulesChanged)
        {
            IsDirty = true;
        }

        RaiseAllProperties();
        return serializationRulesChanged;
    }

    private BinRuleSet ActiveProfileRules()
    {
        var rules = CreateRules(CurrentDocument?.Symbols, CurrentDocument?.Format ?? WaferMapFormat.Classic);
        return rules;
    }

    private bool HasSerializationRuleChanges(BinRuleSet candidate)
        => CurrentDocument is not null &&
           !BinRuleSet.HasSameSerializationSemantics(CurrentRules, candidate);

    private void SetCurrentRules(BinRuleSet rules)
    {
        CurrentRules = rules;
        RuleRows = CreateRuleRows(rules);
        Statistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules);
        RecalculateFilteredStatistics(rules);
        LegendItems = CurrentDocument is null
            ? Array.Empty<LegendItemViewModel>()
            : CreateLegend(CurrentDocument, rules);
        SelectionStatistics = CurrentDocument is null || _selectedIndices.Count == 0
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.Calculate(CurrentDocument, rules, _selectedIndices);
    }

    private void RecalculateFilteredStatistics(BinRuleSet? rules = null)
    {
        var effectiveRules = rules ?? CurrentRules;
        FilteredStatistics = CurrentDocument is null
            ? WaferMapStatistics.Empty
            : WaferMapStatisticsCalculator.CalculateFiltered(
                CurrentDocument,
                effectiveRules,
                rule => rule.IsVisible && CategoryVisibility.IsVisible(rule.Category));
    }

    private BinRuleSet CreateRules(IEnumerable<string>? symbols, WaferMapFormat format = WaferMapFormat.Classic)
    {
        var profile = ActiveProfile();
        var rules = BinRuleSet.CreateDefault().ReplaceRules(
            (profile.BinRules ?? new List<BinRule>())
                .Where(rule => rule is not null && !string.IsNullOrWhiteSpace(rule.Symbol)));

        if (symbols is not null)
        {
            rules.MergeDiscoveredSymbols(symbols, format);
        }

        return rules;
    }

    private static IReadOnlyList<BinRuleViewModel> CreateRuleRows(BinRuleSet rules)
        => rules.Rules.Values
            .OrderBy(rule => CategoryOrder(rule.Category))
            .ThenBy(rule => rule.Symbol, StringComparer.Ordinal)
            .Select(rule => new BinRuleViewModel(rule))
            .ToArray();

    private IReadOnlyList<LegendItemViewModel> CreateLegend(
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
                    IsVisible = rule.IsVisible && CategoryVisibility.IsVisible(rule.Category)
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
            Display = active.Display?.Clone() ?? new DisplayOptions(),
            TextImport = active.TextImport.Clone(),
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
        var profile = FindProfile(_settings.ActiveProfileName);
        if (profile is null)
        {
            profile = _settings.Profiles[0];
            _settings.ActiveProfileName = profile.Name;
        }

        profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Default" : profile.Name.Trim();
        profile.BinRules ??= new List<BinRule>();
        profile.Display ??= new DisplayOptions();
        profile.TextImport ??= new TextImportOptions();
        return profile;
    }

    private WaferMapProfile? FindProfile(string name)
        => _settings.Profiles.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    private void EnsureProfiles()
    {
        _settings.Profiles = (_settings.Profiles ?? new List<WaferMapProfile>())
            .Where(profile => profile is not null)
            .ToList();
        if (_settings.Profiles.Count == 0)
        {
            var profile = new WaferMapProfile();
            _settings.Profiles.Add(profile);
            _settings.ActiveProfileName = profile.Name;
        }

        ActiveProfile();
    }

    private string MakeUniqueProfileName(string baseName)
    {
        if (FindProfile(baseName) is null)
        {
            return baseName;
        }

        for (var index = 2; ; index++)
        {
            var candidate = $"{baseName} ({index})";
            if (FindProfile(candidate) is null)
            {
                return candidate;
            }
        }
    }

    private static string NormalizeProfileName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }

    private void RaiseProfileProperties()
    {
        RaisePropertyChanged(nameof(ProfileNames));
        RaisePropertyChanged(nameof(ActiveProfileName));
        RaisePropertyChanged(nameof(ActiveDisplayOptions));
    }

    private void RaiseAllProperties()
    {
        RaisePropertyChanged(nameof(CurrentFilePath));
        RaisePropertyChanged(nameof(CurrentDocument));
        RaisePropertyChanged(nameof(IsDirty));
        RaisePropertyChanged(nameof(CanSave));
        RaisePropertyChanged(nameof(CurrentRules));
        RaisePropertyChanged(nameof(Statistics));
        RaisePropertyChanged(nameof(FilteredStatistics));
        RaisePropertyChanged(nameof(SelectionStatistics));
        RaisePropertyChanged(nameof(RuleRows));
        RaisePropertyChanged(nameof(LegendItems));
        RaiseProfileProperties();
    }

    private static int CategoryOrder(BinCategory category) => category switch
    {
        BinCategory.NoDie => 0,
        BinCategory.Pass => 1,
        BinCategory.Fail => 2,
        _ => 3
    };
}
