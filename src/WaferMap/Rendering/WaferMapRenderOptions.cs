using WaferMap.Configuration;
using WaferMap.Models;

namespace WaferMap.Rendering;

public sealed class WaferMapRenderOptions
{
    public bool ShowGrid { get; set; } = true;
    public bool ShowCoordinates { get; set; } = true;
    public bool ShowFlat { get; set; } = true;
    public bool ShowNoDieCells { get; set; } = true;
    public double CellGap { get; set; } = 0.08;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
    public string BackgroundColor { get; set; } = "#16191B";
    public string NoDieColor { get; set; } = "#242A2E";
    public BinCategoryVisibility CategoryVisibility { get; set; } = new();

    public void ApplyDisplayOptions(DisplayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        ShowGrid = options.ShowGrid;
        ShowCoordinates = options.ShowCoordinates;
        ShowFlat = options.ShowFlat;
        ShowNoDieCells = options.ShowNoDieCells;
        CellGap = options.CellGap;
        InvertX = options.InvertX;
        InvertY = options.InvertY;
        BackgroundColor = options.BackgroundColor;
        NoDieColor = options.NoDieColor;
    }
}
