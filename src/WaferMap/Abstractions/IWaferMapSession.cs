using System.ComponentModel;
using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Rules;
using WaferMap.ViewModels;

namespace WaferMap.Abstractions;

public interface IWaferMapSession : INotifyPropertyChanged
{
    string? CurrentFilePath { get; }
    WaferMapDocument? CurrentDocument { get; }
    bool IsDirty { get; }
    bool CanSave { get; }
    BinRuleSet CurrentRules { get; }
    WaferMapStatistics Statistics { get; }
    WaferMapStatistics FilteredStatistics { get; }
    WaferMapStatistics SelectionStatistics { get; }
    IReadOnlyList<BinRuleViewModel> RuleRows { get; }
    IReadOnlyList<LegendItemViewModel> LegendItems { get; }
    IReadOnlyList<string> ProfileNames { get; }
    string ActiveProfileName { get; }
    IReadOnlyList<int> SelectedIndices { get; }
    DisplayOptions ActiveDisplayOptions { get; }
    BinCategoryVisibility CategoryVisibility { get; }
    string? SettingsWarningMessage { get; }
    string? SettingsBackupPath { get; }

    TextImportOptions ActiveTextImportOptions { get; }
    IReadOnlyList<BinRule> ActiveConfiguredBinRules { get; }
    void UpdateActiveTextImportOptions(TextImportOptions options);
    Task<TextImportResult> PreviewFileAsync(string path, TextImportOptions options, IReadOnlyList<BinRule> configuredRules, CancellationToken cancellationToken = default);
    void AddBinRule(string symbol);
    void RemoveBinRule(string symbol);
    Task LoadFileAsync(string path);
    bool ChangeSelectedCellsBin(string symbol);
    Task SaveModifiedAsync(string path, CancellationToken cancellationToken = default);
    bool ApplyRuleChanges();
    void SetSelection(IReadOnlyList<int> indices);
    void SetCategoryVisible(BinCategory category, bool isVisible);
    void UpdateActiveDisplayOptions(DisplayOptions options);
    bool CreateProfile(string name);
    void RenameActiveProfile(string name);
    bool DeleteActiveProfile();
    bool SwitchProfile(string name);
    void SaveProfile();
    bool ImportProfile(string path);
    void ExportProfile(string path);
    bool ResetRules();
}