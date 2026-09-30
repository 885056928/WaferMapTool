using Main.Presentation;
using WaferMap.Controls;
using WaferMap.Parsing;
using WaferMap.Models;
namespace MvvmRegression;
internal static class PresenterTests
{
    [Case("Presenter")]
    public static void IncreasedZoomPreservesPointerAnchorAndStopsAtLimit()
    {
        var viewport = new WaferMap.Interaction.ViewportState { Zoom = 64, CenterX = 10, CenterY = 5 };
        var anchor = viewport.ScreenToDisplay(100, 80, 800, 600);
        viewport.ZoomAt(100, 80, 800, 600, 2);
        Assert.That(viewport.Zoom == 128, "最大缩放应允许超过原有 64 倍");
        var after = viewport.ScreenToDisplay(100, 80, 800, 600);
        Assert.That(Math.Abs(anchor.X - after.X) < 1e-10 && Math.Abs(anchor.Y - after.Y) < 1e-10);
        viewport.ZoomAt(100, 80, 800, 600, 2); Assert.That(viewport.Zoom == 128);
        viewport.Fit(1, 1, 800, 600); Assert.That(viewport.Zoom == 128);
    }

    [Case("Presenter")]
    public static void MapsStateAndUnsubscribes()
    {
        var control = new WaferMapControl();
        var map = new WaferMapPresenter(control);
        var document = new TextWaferMapParser().Parse("X:2\nY:1\n$ K\n");
        map.SetDocument(document, false);
        control.Viewport.Zoom = 23; control.Viewport.CenterX = 7; control.Viewport.CenterY = 8;
        map.SetDocument(document.WithCellSymbol(new[] { 0 }, "K"), true);
        var state = map.CaptureViewState();
        Assert.That(state.Zoom == 23 && state.CenterX == 7 && state.CenterY == 8);
        map.SetSelection(new[] { 0 }); map.SetSearchMatches(new[] { 1 }); map.SetHighlightedSymbol("K");
        Assert.That(control.SelectedIndices.Contains(0) && control.SearchMatches.Contains(1) && control.HighlightedSymbol == "K");
        var events = 0; map.ViewportChanged += (_, _) => events++;
        map.Rotate(); Assert.That(map.CaptureViewState().Rotation == RotationAngle.Degrees90 && events == 1);
        map.Dispose(); control.RotateClockwise(); Assert.That(events == 1);
    }
}
