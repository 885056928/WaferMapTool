using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WaferMap.Configuration;

public sealed class WaferMapSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public WaferMapSettingsStore(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WaferMapTool",
            "settings.json");
    }

    public string SettingsPath { get; }

    public WaferMapSettings Load()
    {
        if (!File.Exists(SettingsPath))
        {
            return WaferMapSettings.CreateDefault();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<WaferMapSettings>(
                File.ReadAllText(SettingsPath),
                JsonOptions);

            if (settings is null || settings.Profiles is null || settings.Profiles.Count == 0)
            {
                throw new JsonException("Settings contain no profiles.");
            }

            return settings;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            var backupPath = SettingsPath + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}";
            File.Copy(SettingsPath, backupPath, overwrite: true);
            return WaferMapSettings.CreateDefault();
        }
    }

    public void Save(WaferMapSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var directory = Path.GetDirectoryName(Path.GetFullPath(SettingsPath))!;
        Directory.CreateDirectory(directory);
        var temporaryPath = SettingsPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }

    public WaferMapProfile ImportProfile(string path)
    {
        var profile = JsonSerializer.Deserialize<WaferMapProfile>(File.ReadAllText(path), JsonOptions)
            ?? throw new JsonException("Profile file contains no profile.");
        return profile;
    }

    public void ExportProfile(WaferMapProfile profile, string path)
    {
        ArgumentNullException.ThrowIfNull(profile);
        File.WriteAllText(path, JsonSerializer.Serialize(profile, JsonOptions));
    }
}
