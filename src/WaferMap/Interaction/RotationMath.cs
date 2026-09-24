using WaferMap.Models;

namespace WaferMap.Interaction;

public static class RotationMath
{
    public static CellCoordinate GetDisplaySize(
        int width,
        int height,
        RotationAngle angle,
        bool invertX = false,
        bool invertY = false)
        => angle is RotationAngle.Degrees90 or RotationAngle.Degrees270
            ? new CellCoordinate(height, width)
            : new CellCoordinate(width, height);

    public static CellCoordinate ToDisplay(
        int x,
        int y,
        int width,
        int height,
        RotationAngle angle,
        bool invertX = false,
        bool invertY = false)
    {
        var rotated = angle switch
        {
            RotationAngle.Degrees90 => new CellCoordinate(height - 1 - y, x),
            RotationAngle.Degrees180 => new CellCoordinate(width - 1 - x, height - 1 - y),
            RotationAngle.Degrees270 => new CellCoordinate(y, width - 1 - x),
            _ => new CellCoordinate(x, y)
        };
        var displaySize = GetDisplaySize(width, height, angle, invertX, invertY);
        return new CellCoordinate(
            invertX ? displaySize.X - 1 - rotated.X : rotated.X,
            invertY ? displaySize.Y - 1 - rotated.Y : rotated.Y);
    }

    public static CellCoordinate ToOriginal(
        int x,
        int y,
        int width,
        int height,
        RotationAngle angle,
        bool invertX = false,
        bool invertY = false)
    {
        var displaySize = GetDisplaySize(width, height, angle, invertX, invertY);
        var rotatedX = invertX ? displaySize.X - 1 - x : x;
        var rotatedY = invertY ? displaySize.Y - 1 - y : y;

        return angle switch
        {
            RotationAngle.Degrees90 => new CellCoordinate(rotatedY, height - 1 - rotatedX),
            RotationAngle.Degrees180 => new CellCoordinate(width - 1 - rotatedX, height - 1 - rotatedY),
            RotationAngle.Degrees270 => new CellCoordinate(width - 1 - rotatedY, rotatedX),
            _ => new CellCoordinate(rotatedX, rotatedY)
        };
    }
}
