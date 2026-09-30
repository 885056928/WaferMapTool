using WaferMap.Models;
namespace MvvmRegression;
internal static class PersistenceTests
{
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
        foreach (var payload in new[] { "null", "[null]", "[{\"Symbol\":\"3\",\"Category\":99}]", "[{\"Symbol\":\"3\"},{\"Symbol\":\"3\"}]" })
        {
            System.IO.File.WriteAllText(f.File("invalid.txt"), $"COLCT:1\nROWCT:1\nWaferMapToolRules:{payload}\nRowData:3\n");
            await Assert.Throws<WaferMap.Parsing.WaferMapParseException>(() => f.Session.LoadFileAsync(f.File("invalid.txt")));
            Assert.That(ReferenceEquals(document, f.Session.CurrentDocument));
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
