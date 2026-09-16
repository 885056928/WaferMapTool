using WaferMap.Models;

namespace WaferMap.Interaction;

public static class WaferMapHitTester
{
    public static int? HitTest(
        WaferMapDocument document,
        ViewportState viewport,
        double screenX,
        double screenY,
        double viewportWidth,
        double viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(viewport);

        if (viewportWidth <= 0 || viewportHeight <= 0 || viewport.Zoom <= 0 ||
            screenX < viewport.LeftInset || screenY < viewport.TopInset)
        {
            return null;
        }

        var display = viewport.ScreenToDisplay(screenX, screenY, viewportWidth, viewportHeight);
        var displaySize = RotationMath.GetDisplaySize(
            document.Width,
            document.Height,
            viewport.Rotation,
            viewport.InvertX,
            viewport.InvertY);
        var displayX = (int)Math.Floor(display.X);
        var displayY = (int)Math.Floor(display.Y);
        if ((uint)displayX >= (uint)displaySize.X || (uint)displayY >= (uint)displaySize.Y)
        {
            return null;
        }

        var original = RotationMath.ToOriginal(
            displayX,
            displayY,
            document.Width,
            document.Height,
            viewport.Rotation,
            viewport.InvertX,
            viewport.InvertY);
        return document.GetCellIndex(original.X, original.Y);
    }
}
