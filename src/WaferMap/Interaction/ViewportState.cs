using SkiaSharp;
using WaferMap.Models;

namespace WaferMap.Interaction;

public sealed class ViewportState
{
    private const double MaximumZoom = 128;
    public double Zoom { get; set; } = 1;
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public RotationAngle Rotation { get; set; } = RotationAngle.Degrees0;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
    public double LeftInset { get; set; }
    public double TopInset { get; set; }

    public void Fit(
        int displayWidth,
        int displayHeight,
        double viewportWidth,
        double viewportHeight,
        double padding = 24)
    {
        var content = GetContentBounds(viewportWidth, viewportHeight);
        var usableWidth = Math.Max(1, content.Width - padding * 2);
        var usableHeight = Math.Max(1, content.Height - padding * 2);
        Zoom = Math.Clamp(Math.Min(usableWidth / displayWidth, usableHeight / displayHeight), 0.05, MaximumZoom);
        CenterX = displayWidth / 2d;
        CenterY = displayHeight / 2d;
    }

    public (double X, double Y) DisplayToScreen(double x, double y, double viewportWidth, double viewportHeight)
    {
        var content = GetContentBounds(viewportWidth, viewportHeight);
        return (
            content.Left + content.Width / 2d + (x - CenterX) * Zoom,
            content.Top + content.Height / 2d + (y - CenterY) * Zoom);
    }

    public (double X, double Y) ScreenToDisplay(double x, double y, double viewportWidth, double viewportHeight)
    {
        var content = GetContentBounds(viewportWidth, viewportHeight);
        return (
            CenterX + (x - content.Left - content.Width / 2d) / Zoom,
            CenterY + (y - content.Top - content.Height / 2d) / Zoom);
    }

    public void ZoomAt(
        double x,
        double y,
        double viewportWidth,
        double viewportHeight,
        double factor)
    {
        var content = GetContentBounds(viewportWidth, viewportHeight);
        var anchor = ScreenToDisplay(x, y, viewportWidth, viewportHeight);
        Zoom = Math.Clamp(Zoom * factor, 0.05, MaximumZoom);
        CenterX = anchor.X - (x - content.Left - content.Width / 2d) / Zoom;
        CenterY = anchor.Y - (y - content.Top - content.Height / 2d) / Zoom;
    }

    public void PanBy(double deltaX, double deltaY)
    {
        CenterX -= deltaX / Zoom;
        CenterY -= deltaY / Zoom;
    }

    public SKMatrix CreateCanvasMatrix(double viewportWidth, double viewportHeight)
    {
        var content = GetContentBounds(viewportWidth, viewportHeight);
        return new SKMatrix
        {
            ScaleX = (float)Zoom,
            ScaleY = (float)Zoom,
            TransX = (float)(content.Left + content.Width / 2d - CenterX * Zoom),
            TransY = (float)(content.Top + content.Height / 2d - CenterY * Zoom),
            Persp2 = 1
        };
    }

    private (double Left, double Top, double Width, double Height) GetContentBounds(
        double viewportWidth,
        double viewportHeight)
    {
        var left = Math.Clamp(LeftInset, 0, Math.Max(0, viewportWidth - 1));
        var top = Math.Clamp(TopInset, 0, Math.Max(0, viewportHeight - 1));
        return (left, top, Math.Max(1, viewportWidth - left), Math.Max(1, viewportHeight - top));
    }
}
