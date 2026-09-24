using Main.Presentation;
using WaferMap.Controls;
using WaferMap.Parsing;
using WaferMap.Models;
namespace MvvmRegression;
internal static class PresenterTests
{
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
