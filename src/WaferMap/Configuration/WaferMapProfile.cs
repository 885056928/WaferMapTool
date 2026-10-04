using WaferMap.Models;

namespace WaferMap.Configuration;

public sealed class WaferMapProfile
{
    public string Name { get; set; } = "Default";
    public List<BinRule> BinRules { get; set; } = new();
    public DisplayOptions Display { get; set; } = new();
    public TextImportOptions TextImport { get; set; } = new();
}
