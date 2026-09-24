namespace WaferMap.Models;

public sealed record LegendItem(
    string Symbol,
    string DisplayName,
    BinCategory Category,
    string ColorHex,
    int Count,
    bool IsVisible);
