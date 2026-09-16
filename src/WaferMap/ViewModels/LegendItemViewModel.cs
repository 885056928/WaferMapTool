using WaferMap.Models;

namespace WaferMap.ViewModels;

public sealed class LegendItemViewModel
{
    public required string Symbol { get; init; }
    public required string DisplayName { get; init; }
    public required string ColorHex { get; init; }
    public required BinCategory Category { get; init; }
    public required int Count { get; init; }
    public bool IsVisible { get; init; }

    public string CategoryText => Category switch
    {
        BinCategory.NoDie => "无芯片",
        BinCategory.Pass => "Pass",
        BinCategory.Fail => "Fail",
        _ => "自定义"
    };
}
