namespace WaferMap.Configuration;

public sealed class DisplayOptions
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

    public DisplayOptions Clone() => new()
    {
        ShowGrid = ShowGrid,
        ShowCoordinates = ShowCoordinates,
        ShowFlat = ShowFlat,
        ShowNoDieCells = ShowNoDieCells,
        CellGap = CellGap,
        InvertX = InvertX,
        InvertY = InvertY,
        BackgroundColor = BackgroundColor,
        NoDieColor = NoDieColor
    };
}
