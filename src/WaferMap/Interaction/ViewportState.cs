using SkiaSharp;
using WaferMap.Models;

namespace WaferMap.Interaction;

public sealed class ViewportState
{
    public double Zoom { get; set; } = 1;
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public RotationAngle Rotation { get; set; } = RotationAngle.Degrees0;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }

    public void Fit(
        int displayWidth,
        int displayHeight,
        double viewportWidth,
        double viewportHeight,
        double padding = 24)
    {
        var usableWidth = Math.Max(1, viewportWidth - padding * 2);
        var usableHeight = Math.Max(1, viewportHeight - padding * 2);
        Zoom = Math.Clamp(Math.Min(usableWidth / displayWidth, usableHeight / displayHeight), 0.05, 32);
        CenterX = displayWidth / 2d;
        CenterY = displayHeight / 2d;
    }

    public (double X, double Y) DisplayToScreen(double x, double y, double viewportWidth, double viewportHeight)
        => (
            viewportWidth / 2d + (x - CenterX) * Zoom,
            viewportHeight / 2d + (y - CenterY) * Zoom);

    public (double X, double Y) ScreenToDisplay(double x, double y, double viewportWidth, double viewportHeight)
        => (
            CenterX + (x - viewportWidth / 2d) / Zoom,
            CenterY + (y - viewportHeight / 2d) / Zoom);

    public void ZoomAt(
        double x,
        double y,
        double viewportWidth,
        double viewportHeight,
        double factor)
    {
        var anchor = ScreenToDisplay(x, y, viewportWidth, viewportHeight);
        Zoom = Math.Clamp(Zoom * factor, 0.05, 32);
        CenterX = anchor.X - (x - viewportWidth / 2d) / Zoom;
        CenterY = anchor.Y - (y - viewportHeight / 2d) / Zoom;
    }

    public void PanBy(double deltaX, double deltaY)
    {
        CenterX -= deltaX / Zoom;
        CenterY -= deltaY / Zoom;
    }

    public SKMatrix CreateCanvasMatrix(double viewportWidth, double viewportHeight)
    {
        return new SKMatrix
        {
            ScaleX = (float)Zoom,
            ScaleY = (float)Zoom,
            TransX = (float)(viewportWidth / 2d - CenterX * Zoom),
            TransY = (float)(viewportHeight / 2d - CenterY * Zoom),
            Persp2 = 1
        };
    }
}
