using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Parsing;
using Xunit;

namespace WaferMap.Tests.Interaction;

public sealed class SelectionServiceTests
{
    [Fact]
    public void GetIndices_SelectsCellsInsideDisplayRectangle()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var viewport = new ViewportState { Zoom = 10, CenterX = 1.5, CenterY = 1 };

        var indices = SelectionService.GetIndices(document, viewport, 0, 0, 34, 20, 60, 40);

        Assert.Equal(new[] { 0, 1, 3, 4 }, indices.OrderBy(x => x));
    }

    [Fact]
    public void GetIndices_UsesRotatedDisplayGeometry()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var viewport = new ViewportState
        {
            Zoom = 10,
            CenterX = 1,
            CenterY = 1.5,
            Rotation = RotationAngle.Degrees90
        };

        var indices = SelectionService.GetIndices(document, viewport, 0, 0, 29, 19, 60, 40);

        Assert.Equal(new[] { 3, 4 }, indices);
    }
}
