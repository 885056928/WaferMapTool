using System.Text.Json;
using WaferMap.Configuration;
using WaferMap.Models;
using Xunit;

namespace WaferMap.Tests.Configuration;

public sealed class WaferMapSettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsProfile()
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "settings.json");
            var store = new WaferMapSettingsStore(path);
            var settings = WaferMapSettings.CreateDefault();
            settings.ActiveProfile.BinRules.Add(new BinRule
            {
                Symbol = "K",
                Category = BinCategory.Custom,
                DisplayName = "Metal short",
                ColorHex = "#123456",
                IsVisible = false,
                IncludeInStatistics = true
            });

            store.Save(settings);
            var loaded = store.Load();

            Assert.Equal("K", loaded.ActiveProfile.BinRules.Single().Symbol);
            Assert.Equal(BinCategory.Custom, loaded.ActiveProfile.BinRules.Single().Category);
            Assert.Equal("#123456", loaded.ActiveProfile.BinRules.Single().ColorHex);
            Assert.False(loaded.ActiveProfile.BinRules.Single().IsVisible);
            Assert.True(loaded.ActiveProfile.BinRules.Single().IncludeInStatistics);
        });
    }

    [Fact]
    public void SaveAndLoad_RoundTripsMultipleProfilesAndActiveSelection()
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "settings.json");
            var store = new WaferMapSettingsStore(path);
            var settings = WaferMapSettings.CreateDefault();
            settings.Profiles.Add(new WaferMapProfile { Name = "Customer A" });
            settings.ActiveProfileName = "customer a";
            settings.Profiles[1].Display.ShowGrid = false;
            settings.Profiles[1].Display.CellGap = 0.25;

            store.Save(settings);
            var loaded = store.Load();

            Assert.Equal(2, loaded.Profiles.Count);
            Assert.Equal("Customer A", loaded.ActiveProfile.Name);
            Assert.False(loaded.ActiveProfile.Display.ShowGrid);
            Assert.Equal(0.25, loaded.ActiveProfile.Display.CellGap);
        });
    }

    [Fact]
    public void SaveAndLoad_RoundTripsRuleConfirmationState()
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "settings.json");
            var store = new WaferMapSettingsStore(path);
            var settings = WaferMapSettings.CreateDefault();
            settings.ActiveProfile.BinRules.Add(new BinRule
            {
                Symbol = "K",
                Category = BinCategory.Custom,
                IsConfirmed = true
            });

            store.Save(settings);
            var loaded = store.Load();

            Assert.True(loaded.ActiveProfile.BinRules.Single().IsConfirmed);
        });
    }

    [Fact]
    public void ExportAndImportProfile_RoundTripsConfiguredProfile()
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "profile.json");
            var store = new WaferMapSettingsStore(Path.Combine(directory, "settings.json"));
            var profile = new WaferMapProfile
            {
                Name = "Imported",
                Display = new DisplayOptions
                {
                    ShowCoordinates = false,
                    BackgroundColor = "#010203"
                }
            };
            profile.BinRules.Add(new BinRule
            {
                Symbol = "F2",
                Category = BinCategory.Custom,
                DisplayName = "Foreign particle",
                ColorHex = "#654321",
                IsConfirmed = true
            });

            store.ExportProfile(profile, path);
            var imported = store.ImportProfile(path);

            Assert.Equal("Imported", imported.Name);
            Assert.False(imported.Display.ShowCoordinates);
            Assert.Equal("#010203", imported.Display.BackgroundColor);
            Assert.Equal("F2", imported.BinRules.Single().Symbol);
            Assert.Equal(BinCategory.Custom, imported.BinRules.Single().Category);
            Assert.Equal("Foreign particle", imported.BinRules.Single().DisplayName);
            Assert.True(imported.BinRules.Single().IsConfirmed);
        });
    }

    [Fact]
    public void Save_ExistingSettings_ReplacesFileWithoutLeavingTemporaryFile()
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "settings.json");
            var store = new WaferMapSettingsStore(path);
            File.WriteAllText(path, "{\"Version\":1,\"ActiveProfileName\":\"Old\",\"Profiles\":[{\"Name\":\"Old\"}]}");

            var settings = WaferMapSettings.CreateDefault();
            settings.ActiveProfile.Name = "New";
            settings.ActiveProfileName = "New";
            store.Save(settings);

            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));
            Assert.Equal("New", store.Load().ActiveProfile.Name);
        });
    }

    [Fact]
    public void Load_CorruptJson_BacksUpOriginalAndReturnsDefault()
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "settings.json");
            var store = new WaferMapSettingsStore(path);
            File.WriteAllText(path, "{not valid json");

            var loaded = store.Load();
            var backups = Directory.GetFiles(directory, "settings.json.corrupt-*");

            Assert.Equal("Default", loaded.ActiveProfile.Name);
            Assert.Single(backups);
            Assert.Equal("{not valid json", File.ReadAllText(backups[0]));
        });
    }

    [Theory]
    [InlineData("{\"Version\":1,\"ActiveProfileName\":\"Default\",\"Profiles\":[]}")]
    [InlineData("{\"Version\":1,\"ActiveProfileName\":\"Default\",\"Profiles\":null}")]
    public void Load_SettingsWithoutUsableProfile_BacksUpOriginalAndReturnsDefault(string json)
    {
        InTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "settings.json");
            var store = new WaferMapSettingsStore(path);
            File.WriteAllText(path, json);

            var loaded = store.Load();
            var backups = Directory.GetFiles(directory, "settings.json.corrupt-*");

            Assert.Equal("Default", loaded.ActiveProfile.Name);
            Assert.Single(backups);
            Assert.Equal(json, File.ReadAllText(backups[0]));
        });
    }

    private static void InTemporaryDirectory(Action<string> test)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"WaferMap.Tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            test(directory);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
