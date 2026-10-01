using WaferMap.Models;
namespace MvvmRegression;
internal static class PersistenceTests
{
    [Case("Persistence")]
    public static async Task InvalidImportedProfilesPreserveSessionAndSavedSettings()
    {
        using var f = new Fixture();
        await f.Load();
        f.Session.SaveProfile();
        var disk = System.IO.File.ReadAllText(f.File("settings.json"));
        var rules = f.Session.CurrentRules;
        foreach (var json in new[]
        {
            "{\"Name\":\"Bad\",\"BinRules\":[{\"Symbol\":\"$\",\"DisplayName\":null}]}",
            "{\"Name\":\"Bad\",\"BinRules\":[{\"Symbol\":\"$\",\"Category\":999}]}",
            "{\"Name\":\"Bad\",\"BinRules\":[null]}",
            "{\"Name\":\"Bad\",\"BinRules\":[{\"Symbol\":\"a b\"}]}",
            "{\"Name\":\"Bad\",\"BinRules\":[{\"Symbol\":\"\"}]}",
            "{\"Name\":\"Bad\",\"BinRules\":[{\"Symbol\":\"$\"},{\"Symbol\":\"$\"}]}",
            "{\"Name\":null}",
            "{\"Name\":\"Bad\",\"Display\":{\"CellGap\":1}}"
        })
        {
            System.IO.File.WriteAllText(f.File("profile.json"), json);
            await Assert.Throws<System.Text.Json.JsonException>(() => { f.Session.ImportProfile(f.File("profile.json")); return Task.CompletedTask; });
            Assert.That(f.Session.ActiveProfileName == "Default" && f.Session.ProfileNames.Count == 1);
            Assert.That(ReferenceEquals(rules, f.Session.CurrentRules));
            Assert.That(System.IO.File.ReadAllText(f.File("settings.json")) == disk);
        }
    }

    [Case("Persistence")]
    public static void InvalidStoredProfileIsBackedUpAndLegacyDefaultsStillLoad()
    {
        using var f = new Fixture();
        var store = new WaferMap.Configuration.WaferMapSettingsStore(f.File("loaded.json"));
        var invalid = "{\"Profiles\":[{\"Name\":\"Bad\",\"BinRules\":[{\"Symbol\":\"$\",\"DisplayName\":null}]}]}";
        System.IO.File.WriteAllText(store.SettingsPath, invalid);
        Assert.That(store.Load().ActiveProfile.Name == "Default" && store.LastLoadWarning is not null);
        Assert.That(store.LastLoadBackupPath is not null && System.IO.File.ReadAllText(store.LastLoadBackupPath) == invalid);
        Assert.That(System.IO.File.ReadAllText(store.SettingsPath) == invalid);
        System.IO.File.WriteAllText(store.SettingsPath, "{\"Profiles\":[{\"Name\":\"Legacy\",\"BinRules\":null,\"Display\":null}]}");
        var loaded = store.Load();
        Assert.That(store.LastLoadWarning is null && loaded.ActiveProfile.Name == "Legacy");
        Assert.That(loaded.ActiveProfile.BinRules is not null && loaded.ActiveProfile.Display is not null);
    }

    [Case("Persistence")]
    public static async Task FailedMapSaveKeepsOriginalErrorAndRemovesTemporaryFile()
    {
        using var f = new Fixture();
        await f.Load();
        var path = f.File("blocked.txt");
        Directory.CreateDirectory(path);
        await Assert.Throws<UnauthorizedAccessException>(() => f.Session.SaveModifiedAsync(path));
        Assert.That(!Directory.EnumerateFiles(f.Root, ".blocked.txt.*.tmp").Any());
    }

    [Case("Persistence")]
    public static async Task ClassicRulesSurviveFreshSessionAndRepeatedSave()
    {
        using var f = new Fixture();
        await f.Load("X:3\nY:1\n$ K .\n");
        var pass = f.Session.RuleRows.Single(row => row.Symbol == "$");
        pass.Category = BinCategory.Fail;
        var fail = f.Session.RuleRows.Single(row => row.Symbol == "K");
        fail.Category = BinCategory.Custom;
        fail.IncludeInStatistics = false;
        fail.ExcludeFromYield = true;
        Assert.That(f.Session.ApplyRuleChanges() && f.Session.IsDirty);
        await f.Session.SaveModifiedAsync(f.File("classic.txt"));
        Assert.That(!f.Session.IsDirty);
        for (var round = 0; round < 2; round++)
        {
            // 使用独立配置重开，避免原会话的内存规则掩盖文件规则丢失。
            var fresh = new WaferMap.ViewModels.WaferMapSession(f.File($"fresh-{round}.json"));
            await fresh.LoadFileAsync(f.File("classic.txt"));
            Assert.That(fresh.CurrentDocument!.Format == WaferMapFormat.Classic);
            Assert.That(fresh.CurrentDocument.GetSymbol(0, 0) == "$" && fresh.CurrentDocument.GetSymbol(1, 0) == "K");
            Assert.That(fresh.CurrentRules.GetRule("$").Category == BinCategory.Fail, "Classic 文件应保留修改后的分类");
            var rule = fresh.CurrentRules.GetRule("K");
            Assert.That(rule.Category == BinCategory.Custom && !rule.IncludeInStatistics && rule.ExcludeFromYield);
            Assert.That(fresh.Statistics.PassCount == 0 && fresh.Statistics.FailCount == 1);
            Assert.That(fresh.CurrentDocument.Metadata.HeaderFail == 1);
            await fresh.SaveModifiedAsync(f.File("classic.txt"));
        }
    }

    [Case("Persistence")]
    public static async Task RowDataRuleEditsSurviveReload()
    {
        using var f = new Fixture();
        await f.Load("Column Count:3\nRow Count:1\nBinInformation:3, 1, PASS\nRow Data:.3.\n");
        f.Session.RuleRows.Single(row => row.Symbol == "3").Category = BinCategory.Fail;
        Assert.That(f.Session.ApplyRuleChanges() && f.Session.CanSave, "分类修改应允许保存");
        await f.Session.SaveModifiedAsync(f.File("saved.txt"));
        await f.Session.LoadFileAsync(f.File("saved.txt"));
        Assert.That(f.Session.Statistics.PassCount == 0 && f.Session.Statistics.FailCount == 1, "重载不应恢复旧分类");
        var row = f.Session.RuleRows.Single(row => row.Symbol == "3");
        row.Category = BinCategory.Custom;
        row.IncludeInStatistics = false;
        row.ExcludeFromYield = true;
        f.Session.ApplyRuleChanges();
        await f.Session.SaveModifiedAsync(f.File("saved.txt"));
        await f.Session.LoadFileAsync(f.File("saved.txt"));
        var rule = f.Session.CurrentRules.GetRule("3");
        Assert.That(rule.Category == BinCategory.Custom && !rule.IncludeInStatistics && rule.ExcludeFromYield);
        var reopened = new WaferMap.ViewModels.WaferMapSession(f.File("fresh-settings.json"));
        await reopened.LoadFileAsync(f.File("saved.txt"));
        Assert.That(reopened.CurrentRules.GetRule("3").Category == BinCategory.Custom, "文件规则不应依赖原会话配置");
    }

    [Case("Persistence")]
    public static async Task InvalidSavedRulesKeepPreviousDocument()
    {
        using var f = new Fixture();
        await f.Load();
        var document = f.Session.CurrentDocument;
        foreach (var payload in new[] { "null", "[null]", "[{\"Symbol\":\"3\",\"DisplayName\":null}]", "[{\"Symbol\":\"3\",\"Category\":99}]", "[{\"Symbol\":\"3\"},{\"Symbol\":\"3\"}]" })
        {
            foreach (var text in new[]
            {
                $"COLCT:1\nROWCT:1\nWaferMapToolRules:{payload}\nRowData:3\n",
                $"X:1\nY:1\nWaferMapToolRules:{payload}\n3\n"
            })
            {
                System.IO.File.WriteAllText(f.File("invalid.txt"), text);
                await Assert.Throws<WaferMap.Parsing.WaferMapParseException>(() => f.Session.LoadFileAsync(f.File("invalid.txt")));
                Assert.That(ReferenceEquals(document, f.Session.CurrentDocument));
            }
        }
    }

    [Case("Persistence")]
    public static async Task FailedProfileChangesPreserveSessionAndCanRetry()
    {
        foreach (var operation in new[] { "create", "rename", "delete", "switch", "import", "save", "reset" })
        {
            using var f = new Fixture();
            await f.Load();
            f.Session.CreateProfile("Second");
            f.Session.SwitchProfile("Default");
            f.Session.RuleRows.Single(row => row.Symbol == "$").Category = BinCategory.Custom;
            f.Session.ApplyRuleChanges();
            f.Session.ExportProfile(f.File("profile.json"));
            var names = f.Session.ProfileNames.ToArray();
            var rules = f.Session.CurrentRules;
            var dirty = f.Session.IsDirty;
            var disk = System.IO.File.ReadAllText(f.File("settings.json"));
            void Change()
            {
                switch (operation)
                {
                    case "create": f.Session.CreateProfile("Third"); break;
                    case "rename": f.Session.RenameActiveProfile("Renamed"); break;
                    case "delete": f.Session.DeleteActiveProfile(); break;
                    case "switch": f.Session.SwitchProfile("Second"); break;
                    case "import": f.Session.ImportProfile(f.File("profile.json")); break;
                    case "save": f.Session.SaveProfile(); break;
                    case "reset": f.Session.ResetRules(); break;
                }
            }
            Directory.CreateDirectory(f.File("settings.json.tmp"));
            await Assert.Throws<UnauthorizedAccessException>(() => { Change(); return Task.CompletedTask; });
            Assert.That(f.Session.ActiveProfileName == "Default" && names.SequenceEqual(f.Session.ProfileNames), operation);
            Assert.That(ReferenceEquals(rules, f.Session.CurrentRules) && dirty == f.Session.IsDirty, operation);
            Assert.That(disk == System.IO.File.ReadAllText(f.File("settings.json")), operation);
            Directory.Delete(f.File("settings.json.tmp"));
            // 再次读取当前方案，确认失败的重置没有偷偷改写内存中的规则列表。
            f.Session.SwitchProfile("Default");
            Assert.That(f.Session.CurrentRules.GetRule("$").Category == BinCategory.Custom, operation);
            Change();
        }
    }
}
