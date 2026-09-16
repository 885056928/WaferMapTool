using WaferMap.Interaction;
using Xunit;

namespace WaferMap.Tests.Interaction;

public sealed class ViewportStateTests
{
    [Fact]
    public void Fit_CentersDisplayInViewport()
    {
        var viewport = new ViewportState();

        viewport.Fit(displayWidth: 100, displayHeight: 50, viewportWidth: 500, viewportHeight: 400, padding: 20);

        Assert.Equal(50, viewport.CenterX);
        Assert.Equal(25, viewport.CenterY);
        Assert.True(viewport.Zoom > 0);
    }

    [Fact]
    public void ZoomAt_KeepsAnchorUnderCursor()
    {
        var viewport = new ViewportState { Zoom = 1, CenterX = 50, CenterY = 50 };
        var before = viewport.ScreenToDisplay(200, 100, 400, 200);

        viewport.ZoomAt(200, 100, 400, 200, 2);
        var after = viewport.ScreenToDisplay(200, 100, 400, 200);

        Assert.Equal(before.X, after.X, 8);
        Assert.Equal(before.Y, after.Y, 8);
    }

    [Fact]
    public void ScreenToDisplay_RoundTripsThroughDisplayToScreen()
    {
        var viewport = new ViewportState { Zoom = 2.5, CenterX = 10, CenterY = 20 };

        var display = viewport.ScreenToDisplay(300, 150, 640, 360);
        var screen = viewport.DisplayToScreen(display.X, display.Y, 640, 360);

        Assert.Equal(300, screen.X, 8);
        Assert.Equal(150, screen.Y, 8);
    }

    [Fact]
    public void PanBy_TranslatesCenterInDisplayCoordinates()
    {
        var viewport = new ViewportState { Zoom = 2, CenterX = 50, CenterY = 50 };

        viewport.PanBy(20, -10);

        Assert.Equal(40, viewport.CenterX);
        Assert.Equal(55, viewport.CenterY);
    }
}
