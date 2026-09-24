namespace WaferMap.Configuration;

public sealed class WaferMapSettings
{
    public int Version { get; set; } = 1;
    public string ActiveProfileName { get; set; } = "Default";
    public List<WaferMapProfile> Profiles { get; set; } = new();

    public WaferMapProfile ActiveProfile =>
        Profiles.FirstOrDefault(profile =>
            string.Equals(profile.Name, ActiveProfileName, StringComparison.OrdinalIgnoreCase))
        ?? Profiles[0];

    public static WaferMapSettings CreateDefault()
    {
        var profile = new WaferMapProfile();
        return new WaferMapSettings
        {
            ActiveProfileName = profile.Name,
            Profiles = new List<WaferMapProfile> { profile }
        };
    }
}
