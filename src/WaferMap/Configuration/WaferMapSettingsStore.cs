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
    public string? LastLoadBackupPath { get; private set; }
    public string? LastLoadWarning { get; private set; }

    public WaferMapSettings Load()
    {
        LastLoadBackupPath = null;
        LastLoadWarning = null;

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

            settings.Profiles = settings.Profiles.Where(profile => profile is not null).ToList();
            if (settings.Profiles.Count == 0)
            {
                throw new JsonException("Settings contain no usable profiles.");
            }

            return settings;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            LastLoadWarning = $"配置文件无法读取或内容无效，当前使用默认配置。原因：{exception.Message}";
            var backupPath = SettingsPath + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid():N}";
            try
            {
                File.Copy(SettingsPath, backupPath, overwrite: false);
                LastLoadBackupPath = backupPath;
                LastLoadWarning += $" 已备份到 {backupPath}。";
            }
            catch (Exception backupException) when (backupException is IOException or UnauthorizedAccessException)
            {
                // Recovery must remain available even when the source cannot be backed up.
                LastLoadWarning += $" 备份失败：{backupException.Message}";
            }
            return WaferMapSettings.CreateDefault();
        }
    }

    public void Save(WaferMapSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var fullPath = Path.GetFullPath(SettingsPath);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = fullPath + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public WaferMapProfile ImportProfile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var profile = JsonSerializer.Deserialize<WaferMapProfile>(File.ReadAllText(path), JsonOptions)
            ?? throw new JsonException("Profile file contains no profile.");
        return profile;
    }

    public void ExportProfile(WaferMapProfile profile, string path)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = fullPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(profile, JsonOptions));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
