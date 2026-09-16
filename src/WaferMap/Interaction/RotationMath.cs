using WaferMap.Models;

namespace WaferMap.Interaction;

public static class RotationMath
{
    public static CellCoordinate GetDisplaySize(int width, int height, RotationAngle angle)
        => angle is RotationAngle.Degrees90 or RotationAngle.Degrees270
            ? new CellCoordinate(height, width)
            : new CellCoordinate(width, height);

    public static CellCoordinate ToDisplay(int x, int y, int width, int height, RotationAngle angle)
        => angle switch
        {
            RotationAngle.Degrees90 => new CellCoordinate(height - 1 - y, x),
            RotationAngle.Degrees180 => new CellCoordinate(width - 1 - x, height - 1 - y),
            RotationAngle.Degrees270 => new CellCoordinate(y, width - 1 - x),
            _ => new CellCoordinate(x, y)
        };

    public static CellCoordinate ToOriginal(int x, int y, int width, int height, RotationAngle angle)
        => angle switch
        {
            RotationAngle.Degrees90 => new CellCoordinate(y, height - 1 - x),
            RotationAngle.Degrees180 => new CellCoordinate(width - 1 - x, height - 1 - y),
            RotationAngle.Degrees270 => new CellCoordinate(width - 1 - y, x),
            _ => new CellCoordinate(x, y)
        };
}
