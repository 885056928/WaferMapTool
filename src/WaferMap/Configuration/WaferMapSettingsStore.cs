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

            foreach (var profile in settings.Profiles)
            {
                ValidateProfile(profile);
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
        ValidateProfile(profile);
        return profile;
    }

    /// <summary>
    /// 在导入或启动加载边界校验方案，避免无效规则进入持久化配置后才在搜索等流程中失败。
    /// </summary>
    private static void ValidateProfile(WaferMapProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Name))
            throw new JsonException("方案名称不能为空。");

        // 沿用旧配置对缺省规则列表和显示选项的兼容策略。
        profile.BinRules ??= new();
        profile.Display ??= new();
        profile.TextImport ??= new();
        profile.TextImport.Validate();
        if (!double.IsFinite(profile.Display.CellGap) || profile.Display.CellGap is < 0 or > 0.95)
            throw new JsonException("芯片间隙必须在 0 到 0.95 之间。");

        var symbols = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in profile.BinRules)
        {
            if (rule is null || string.IsNullOrWhiteSpace(rule.Symbol)
                || rule.Symbol.Any(char.IsWhiteSpace))
                throw new JsonException("Bin 规则必须包含非空且不含空白字符的符号。");
            if (!symbols.Add(rule.Symbol))
                throw new JsonException($"Bin 符号重复：{rule.Symbol}。");
            if (!Enum.IsDefined(rule.Category))
                throw new JsonException($"Bin {rule.Symbol} 的分类无效。");
            if (rule.DisplayName is null)
                throw new JsonException($"Bin {rule.Symbol} 的显示名称不能为 null。");
        }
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
