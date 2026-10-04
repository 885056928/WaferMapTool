using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.ViewModels;
namespace MvvmRegression;
internal static class TextImportTests
{
    [Case("Import")]
    public static async Task ImportDraftSurvivesRuleRefresh()
    {
        using var f = new Fixture(); await f.Load();
        using var vm = new Main.ViewModels.ConfigurationViewModel(f.Session, new(), new Dialogs(), new Edits());
        vm.TextImport.RowPrefixesText = "DataRow:";
        vm.RuleRows.Single(r => r.Symbol == "K").DisplayName = "changed"; vm.Refresh();
        Assert.That(vm.TextImport.RowPrefixesText == "DataRow:");
        vm.TextImport.ModeIndex = 1; Assert.That(vm.CommitRules());
        Assert.That(f.Session.ActiveTextImportOptions.RowPrefixes.Single() == "DataRow:");
    }
    [Case("Import")]
    public static async Task PreviewFailurePreservesMainMap()
    {
        using var f = new Fixture(); await f.Load(); var current = f.Session.CurrentDocument;
        var dialogs = new Dialogs(); var state = new Main.Infrastructure.OperationState();
        using var vm = new Main.ViewModels.ConfigurationViewModel(f.Session, state, dialogs, new Edits());
        System.IO.File.WriteAllText(f.File("bad.txt"), "START\nQ\nEND"); dialogs.Paths.Enqueue(f.File("bad.txt"));
        vm.TextImport.ModeIndex = 1; vm.TextImport.StartMarker = "START"; vm.TextImport.EndMarker = "END";
        await vm.TextImport.PreviewCommand.ExecuteAsync();
        Assert.That(vm.TextImport.ValidationMessage.Contains("Unknown") && ReferenceEquals(current, f.Session.CurrentDocument) && state.IsIdle);
    }
    [Case("Import")]
    public static async Task CancelledOrOutdatedPreviewCannotPublish()
    {
        using var f = new Fixture(); await f.Load(); var current = f.Session.CurrentDocument;
        var dialogs = new Dialogs(); var state = new Main.Infrastructure.OperationState();
        using var vm = new Main.ViewModels.ConfigurationViewModel(f.Session, state, dialogs, new Edits());
        System.IO.File.WriteAllText(f.File("preview.txt"), "X:2\nY:1\n$ K"); dialogs.Paths.Enqueue(f.File("preview.txt"));
        var pending = vm.TextImport.PreviewCommand.ExecuteAsync();
        vm.TextImport.RowPrefixesText = "Changed:"; vm.TextImport.CancelPreviewCommand.Execute(null); await pending;
        Assert.That(vm.TextImport.IsPreviewStale && !vm.TextImport.PreviewSummary.Contains("列 ×") && state.IsIdle && ReferenceEquals(current, f.Session.CurrentDocument));
        dialogs.Paths.Enqueue(f.File("preview.txt")); await vm.TextImport.PreviewCommand.ExecuteAsync();
        Assert.That(!vm.TextImport.IsPreviewStale && vm.TextImport.PreviewSummary.Contains("2 列 × 1 行"));
        vm.TextImport.RowPrefixesText = "DataRow:"; Assert.That(vm.TextImport.IsPreviewStale);
    }
    [Case("Import")]
    public static async Task NormalizedSaveCountsUseRestoredRules()
    {
        using var f = new Fixture(); await f.Load(); await f.Session.SaveModifiedAsync(f.File("saved.txt"));
        var fresh = new WaferMapSession(f.File("fresh.json")); await fresh.LoadFileAsync(f.File("saved.txt"));
        Assert.That(!fresh.CurrentDocument!.Metadata.AdditionalHeaders.ContainsKey("ImportWarning"), "Saved rule categories must be used before count diagnostics");
    }
    [Case("Import")]
    public static async Task PreviewAndOpenUseIdenticalConfiguredRules()
    {
        using var f = new Fixture(); await f.Load(); var dialogs = new Dialogs();
        using var vm = new Main.ViewModels.ConfigurationViewModel(f.Session, new(), dialogs, new Edits());
        vm.TextImport.ModeIndex = 1; vm.TextImport.RowPrefixesText = "DataRow:";
        File.WriteAllText(f.File("custom.txt"), "DataRow:$K"); dialogs.Paths.Enqueue(f.File("custom.txt"));
        await vm.TextImport.PreviewCommand.ExecuteAsync();
        Assert.That(vm.TextImport.ValidationMessage.Length == 0 && vm.TextImport.PreviewSummary.Contains("2 列 × 1 行"));
        await f.Session.LoadFileAsync(f.File("custom.txt")); Assert.That(f.Session.CurrentDocument!.GetSymbol(0, 0) == "$");
    }
    [Case("Import")]
    public static async Task AutomaticPreviewDoesNotInheritUneditedSourceRules()
    {
        using var f = new Fixture(); await f.Load(); var dialogs = new Dialogs();
        using var vm = new Main.ViewModels.ConfigurationViewModel(f.Session, new(), dialogs, new Edits());
        File.WriteAllText(f.File("next.txt"), "Column Count:2\nRow Count:1\nPass Die:1\nTotal Fail:1\nBinInformation:$, 1, FAIL\nBinInformation:3, 1, PASS\nRow Data:$3");
        dialogs.Paths.Enqueue(f.File("next.txt")); await vm.TextImport.PreviewCommand.ExecuteAsync();
        Assert.That(vm.TextImport.ValidationMessage.Length == 0 && !vm.TextImport.PreviewSummary.Contains("与已知分类"), "Unedited previous file rules polluted preview diagnostics");
        var preview = await f.Session.PreviewFileAsync(f.File("next.txt"), f.Session.ActiveTextImportOptions, f.Session.ActiveConfiguredBinRules);
        await f.Session.LoadFileAsync(f.File("next.txt"));
        Assert.That(preview.SourceRules.Single(r => r.Symbol == "$").Category == BinCategory.Fail && f.Session.CurrentRules.GetRule("$").Category == BinCategory.Fail);
    }
    [Case("Import")]
    public static async Task InvalidPresetImportPreservesProfileAndDisk()
    {
        using var f = new Fixture(); f.Session.SaveProfile(); var disk = File.ReadAllText(f.File("settings.json"));
        File.WriteAllText(f.File("bad.json"), "{\"Name\":\"Bad\",\"TextImport\":{\"Mode\":\"Auto\",\"PresetId\":\"missing\"}}");
        await Assert.Throws<System.Text.Json.JsonException>(() => { f.Session.ImportProfile(f.File("bad.json")); return Task.CompletedTask; });
        Assert.That(f.Session.ActiveProfileName == "Default" && f.Session.ProfileNames.Count == 1 && disk == File.ReadAllText(f.File("settings.json")));
    }
    [Case("Import")]
    public static async Task CustomerRulesOverrideSourceDefaults()
    {
        using var f = new Fixture();
        f.Session.AddBinRule("$");
        var row = f.Session.RuleRows.Single(r => r.Symbol == "$"); row.Category = BinCategory.Custom; row.ExcludeFromYield = true;
        f.Session.ApplyRuleChanges();
        await f.Load("X:2\nY:1\n$ .");
        Assert.That(f.Session.CurrentRules.GetRule("$").Category == BinCategory.Custom && f.Session.CurrentRules.GetRule("$").ExcludeFromYield);
    }
    [Case("Import")]
    public static async Task PreviewDoesNotPublishDocument()
    {
        using var f = new Fixture(); await f.Load();
        var document = f.Session.CurrentDocument; var path = f.Session.CurrentFilePath; var rules = f.Session.CurrentRules;
        System.IO.File.WriteAllText(f.File("preview.txt"), "START\n.1\n11\nEND");
        var options = new TextImportOptions { Mode = TextImportMode.Custom, StartMarker = "START", EndMarker = "END" };
        var configured = new[] { new BinRule { Symbol = ".", Category = BinCategory.NoDie }, new BinRule { Symbol = "1", Category = BinCategory.Pass } };
        var result = await f.Session.PreviewFileAsync(f.File("preview.txt"), options, configured);
        Assert.That(result.Document.CellCount == 4 && result.FirstDataLine == 2 && result.SourceRules.Single(r => r.Symbol == "1").Category == BinCategory.Pass);
        Assert.That(ReferenceEquals(document, f.Session.CurrentDocument) && ReferenceEquals(rules, f.Session.CurrentRules) && path == f.Session.CurrentFilePath && !f.Session.IsDirty);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.Throws<OperationCanceledException>(() => f.Session.PreviewFileAsync(f.File("preview.txt"), options, configured, cancelled.Token));
        Assert.That(ReferenceEquals(document, f.Session.CurrentDocument));
    }
    [Case("Import")]
    public static async Task FailedLoadPreservesDirtyMap()
    {
        using var f = new Fixture(); await f.Load(); f.Session.SetSelection(new[] { 0 }); f.Session.ChangeSelectedCellsBin("K");
        var old = f.Session.CurrentDocument; var rules = f.Session.CurrentRules;
        f.Session.UpdateActiveTextImportOptions(new TextImportOptions { Mode = TextImportMode.Custom, RowPrefixes = new() { "DataRow:" } });
        await Assert.Throws<WaferMapParseException>(() => f.Load("DataRow:Q"));
        Assert.That(ReferenceEquals(old, f.Session.CurrentDocument) && ReferenceEquals(rules, f.Session.CurrentRules) && f.Session.IsDirty);
    }
    [Case("Import")]
    public static async Task SavedRulesOverrideCustomerRules()
    {
        using var f = new Fixture(); await f.Load();
        f.Session.RuleRows.Single(r => r.Symbol == "$").Category = BinCategory.Custom; f.Session.ApplyRuleChanges();
        await f.Session.SaveModifiedAsync(f.File("saved.txt"));
        var fresh = new WaferMapSession(f.File("fresh.json")); fresh.AddBinRule("$"); fresh.RuleRows.Single(r => r.Symbol == "$").Category = BinCategory.Fail; fresh.ApplyRuleChanges();
        await fresh.LoadFileAsync(f.File("saved.txt"));
        Assert.That(fresh.CurrentRules.GetRule("$").Category == BinCategory.Custom && fresh.CurrentDocument!.Format == WaferMapFormat.RowData);
    }
    [Case("Import")]
    public static void ProfileSaveFailureRestoresImportOptions()
    {
        using var f = new Fixture(); f.Session.UpdateActiveTextImportOptions(new TextImportOptions { Mode = TextImportMode.Custom, RowPrefixes = new() { "DataRow:" } });
        Directory.CreateDirectory(f.File("settings.json"));
        try { f.Session.SaveProfile(); throw new Exception("Save should fail"); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        Assert.That(f.Session.ActiveTextImportOptions.Mode == TextImportMode.Custom && f.Session.ActiveTextImportOptions.RowPrefixes.Single() == "DataRow:");
        Directory.Delete(f.File("settings.json")); f.Session.SaveProfile();
        var copy = new WaferMapSession(f.File("settings.json")); Assert.That(copy.ActiveTextImportOptions.RowPrefixes.Single() == "DataRow:");
    }
    [Case("Import")]
    public static void AddBinBeforeLoading()
    {
        using var f = new Fixture(); f.Session.AddBinRule("001");
        Assert.That(f.Session.CurrentDocument is null && f.Session.RuleRows.Single().Symbol == "001");
        f.Session.RemoveBinRule("001"); Assert.That(f.Session.RuleRows.Count == 0);
    }
}
