using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.ViewModels;
using Xunit;

namespace WaferMap.Tests.ViewModels;

public sealed class WaferMapSessionTests
{
    [Fact]
    public async Task LoadFileAsync_PopulatesDocumentRulesStatisticsAndLegend()
    {
        var directory = CreateTempDirectory();
        try
        {
            var mapPath = Path.Combine(directory, "map.txt");
            await File.WriteAllTextAsync(mapPath, "X : 3\nY : 1\n\n. $ K\n");
            var session = new WaferMapSession(Path.Combine(directory, "settings.json"));

            await session.LoadFileAsync(mapPath);

            Assert.NotNull(session.CurrentDocument);
            Assert.Equal(3, session.CurrentDocument!.CellCount);
            Assert.Equal(1, session.Statistics.PassCount);
            Assert.Equal(1, session.Statistics.FailCount);
            Assert.False(session.CurrentRules.GetRule("K").IsConfirmed);
            Assert.Contains(session.RuleRows, row => row.Symbol == "K" && !row.IsConfirmed);
            Assert.Equal(1, Assert.Single(session.LegendItems, item => item.Symbol == "K").Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task LoadFileAsync_InvalidFile_LeavesPreviousDocumentActive()
    {
        var directory = CreateTempDirectory();
        try
        {
            var validPath = Path.Combine(directory, "valid.txt");
            var invalidPath = Path.Combine(directory, "invalid.txt");
            await File.WriteAllTextAsync(validPath, "X : 2\nY : 1\n\n$ K\n");
            await File.WriteAllTextAsync(invalidPath, "X : 2\nY : 1\n\n$ K .\n");
            var session = new WaferMapSession(Path.Combine(directory, "settings.json"));
            await session.LoadFileAsync(validPath);
            var previousDocument = session.CurrentDocument;

            await Assert.ThrowsAsync<WaferMapParseException>(() => session.LoadFileAsync(invalidPath));

            Assert.Same(previousDocument, session.CurrentDocument);
            Assert.Equal(2, session.Statistics.TotalCells);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ApplyRuleChanges_RecomputesStatistics()
    {
        var directory = CreateTempDirectory();
        try
        {
            var mapPath = Path.Combine(directory, "map.txt");
            await File.WriteAllTextAsync(mapPath, "X : 3\nY : 1\n\n. $ K\n");
            var session = new WaferMapSession(Path.Combine(directory, "settings.json"));
            await session.LoadFileAsync(mapPath);
            var kRule = Assert.Single(session.RuleRows, row => row.Symbol == "K");
            kRule.Category = BinCategory.Custom;

            session.ApplyRuleChanges();

            Assert.Equal(1, session.Statistics.CustomCount);
            Assert.Equal(0, session.Statistics.FailCount);
            Assert.Equal(BinCategory.Custom, session.CurrentRules.GetRule("K").Category);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SetSelection_CalculatesSelectionStatistics()
    {
        var directory = CreateTempDirectory();
        try
        {
            var mapPath = Path.Combine(directory, "map.txt");
            await File.WriteAllTextAsync(mapPath, "X : 3\nY : 1\n\n. $ K\n");
            var session = new WaferMapSession(Path.Combine(directory, "settings.json"));
            await session.LoadFileAsync(mapPath);

            session.SetSelection(new[] { 1, 2 });

            Assert.Equal(2, session.SelectionStatistics.TotalCells);
            Assert.Equal(1, session.SelectionStatistics.PassCount);
            Assert.Equal(1, session.SelectionStatistics.FailCount);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ResetRules_DiscardsSavedCustomRulesAndRestoresDetectedDefaults()
    {
        var directory = CreateTempDirectory();
        try
        {
            var mapPath = Path.Combine(directory, "map.txt");
            var settingsPath = Path.Combine(directory, "settings.json");
            await File.WriteAllTextAsync(mapPath, "X : 3\nY : 1\n\n. $ K\n");
            var session = new WaferMapSession(settingsPath);
            await session.LoadFileAsync(mapPath);
            var kRule = Assert.Single(session.RuleRows, row => row.Symbol == "K");
            kRule.Category = BinCategory.Custom;
            kRule.DisplayName = "Metal short";
            kRule.IsConfirmed = true;
            session.ApplyRuleChanges();
            session.SaveProfile();

            session.ResetRules();

            var resetRule = session.CurrentRules.GetRule("K");
            Assert.Equal(BinCategory.Fail, resetRule.Category);
            Assert.Equal("K", resetRule.DisplayName);
            Assert.False(resetRule.IsConfirmed);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"WaferMapSessionTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
