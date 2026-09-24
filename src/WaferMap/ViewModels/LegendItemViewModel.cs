using WaferMap.Models;

namespace WaferMap.ViewModels;

/// <summary>
/// 图例项的只读呈现数据，包含符号、颜色、数量和分类显示文本。
/// </summary>
public sealed class LegendItemViewModel
{
    #region 图例数据

    public required string Symbol { get; init; }
    public required string DisplayName { get; init; }
    public required string ColorHex { get; init; }
    public required BinCategory Category { get; init; }
    public required int Count { get; init; }
    public bool IsVisible { get; init; }

    #endregion

    #region 分类显示文本

    public string CategoryText => Category switch
    {
        BinCategory.NoDie => "无芯片",
        BinCategory.Pass => "Pass",
        BinCategory.Fail => "Fail",
        _ => "自定义"
    };

    #endregion
}
