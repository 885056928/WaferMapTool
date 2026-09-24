namespace WaferMap.Models;

public sealed class BinRule
{
    public string Symbol { get; set; } = string.Empty;
    public BinCategory Category { get; set; } = BinCategory.Fail;
    public string DisplayName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#D32F2F";
    public bool IsVisible { get; set; } = true;
    public bool IncludeInStatistics { get; set; } = true;
    public bool ExcludeFromYield { get; set; }
    public bool IsConfirmed { get; set; }

    public BinRule Clone() => new()
    {
        Symbol = Symbol,
        Category = Category,
        DisplayName = DisplayName,
        ColorHex = ColorHex,
        IsVisible = IsVisible,
        IncludeInStatistics = IncludeInStatistics,
        ExcludeFromYield = ExcludeFromYield,
        IsConfirmed = IsConfirmed
    };
}
