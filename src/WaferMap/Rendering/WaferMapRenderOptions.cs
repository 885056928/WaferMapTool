namespace WaferMap.Rendering;

public sealed class WaferMapRenderOptions
{
    public bool ShowGrid { get; set; } = true;
    public bool ShowCoordinates { get; set; } = true;
    public bool ShowFlat { get; set; } = true;
    public bool ShowNoDieCells { get; set; } = true;
    public double CellGap { get; set; } = 0.08;
    public string BackgroundColor { get; set; } = "#11161C";
    public string NoDieColor { get; set; } = "#2A3038";
}
