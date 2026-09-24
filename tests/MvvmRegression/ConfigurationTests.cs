using Main.Infrastructure;
using Main.ViewModels;
using WaferMap.Models;
namespace MvvmRegression;
internal static class ConfigurationTests
{
    [Case("Configuration")]
    public static async Task RulesApplyOnceAndOldRowsDetach()
    {
        using var f = new Fixture(); await f.Load();
        using var vm = new ConfigurationViewModel(f.Session, new(), new Dialogs(), new Edits());
        var changes = 0; vm.RulesApplied += (_, _) => changes++;
        var row = vm.RuleRows.First(r => r.Symbol == "K");
        row.Category = BinCategory.Pass;
        Assert.That(f.Session.Statistics.PassCount == 2 && f.Session.IsDirty && changes == 1);
        row.DisplayName = "renamed";
        Assert.That(f.Session.CurrentRules.GetRule("K").DisplayName == "renamed" && changes == 2);
        vm.ProfileName = "Other"; vm.NewProfileCommand.Execute(null);
        var before = changes; row.DisplayName = "stale";
        Assert.That(changes == before && f.Session.CurrentRules.GetRule("K").DisplayName != "stale");
    }
    [Case("Configuration")]
    public static async Task FailedCommitStopsProfileActions()
    {
        using var f = new Fixture(); await f.Load();
        var edits = new Edits { CanCommit = false }; var dialogs = new Dialogs();
        using var vm = new ConfigurationViewModel(f.Session, new(), dialogs, edits);
        var before = f.Session.CurrentRules;
        Assert.That(!vm.CommitRules() && ReferenceEquals(before, f.Session.CurrentRules));
        vm.ProfileName = "Blocked"; vm.NewProfileCommand.Execute(null);
        Assert.That(f.Session.ProfileNames.Count == 1);
        dialogs.Paths.Enqueue(f.File("export.json")); vm.ExportProfileCommand.Execute(null);
        Assert.That(!File.Exists(f.File("export.json")));
    }
    [Case("Configuration")]
    public static void LastProfileAndGapValidation()
    {
        using var f = new Fixture(); var dialogs = new Dialogs();
        using var vm = new ConfigurationViewModel(f.Session, new(), dialogs, new Edits());
        vm.DeleteProfileCommand.Execute(null);
        Assert.That(f.Session.ProfileNames.Count == 1 && dialogs.Errors.Count == 1);
        var gap = f.Session.ActiveDisplayOptions.CellGap;
        vm.CellGapText = "NaN"; Assert.That(f.Session.ActiveDisplayOptions.CellGap == gap);
        vm.CellGapText = "2"; Assert.That(f.Session.ActiveDisplayOptions.CellGap == 0.95);
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try { System.Globalization.CultureInfo.CurrentCulture = new("de-DE"); vm.CellGapText = "0,25"; Assert.That(f.Session.ActiveDisplayOptions.CellGap == 0.25); }
        finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
    }
}
