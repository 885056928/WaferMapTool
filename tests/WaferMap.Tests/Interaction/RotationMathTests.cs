using WaferMap.Interaction;
using WaferMap.Models;
using Xunit;

namespace WaferMap.Tests.Interaction;

public sealed class RotationMathTests
{
    [Theory]
    [InlineData(RotationAngle.Degrees0, 3, 4)]
    [InlineData(RotationAngle.Degrees90, 4, 3)]
    [InlineData(RotationAngle.Degrees180, 3, 4)]
    [InlineData(RotationAngle.Degrees270, 4, 3)]
    public void GetDisplaySize_UsesRotatedDimensions(
        RotationAngle angle,
        int expectedWidth,
        int expectedHeight)
    {
        var result = RotationMath.GetDisplaySize(3, 4, angle);

        Assert.Equal(new CellCoordinate(expectedWidth, expectedHeight), result);
    }

    [Theory]
    [InlineData(RotationAngle.Degrees0, 0, 0, 0, 0)]
    [InlineData(RotationAngle.Degrees90, 0, 0, 3, 0)]
    [InlineData(RotationAngle.Degrees180, 0, 0, 2, 3)]
    [InlineData(RotationAngle.Degrees270, 0, 0, 0, 2)]
    public void ToDisplay_MapsOrigin(RotationAngle angle, int x, int y, int expectedX, int expectedY)
    {
        var result = RotationMath.ToDisplay(x, y, 3, 4, angle);

        Assert.Equal(new CellCoordinate(expectedX, expectedY), result);
    }

    [Theory]
    [InlineData(RotationAngle.Degrees0)]
    [InlineData(RotationAngle.Degrees90)]
    [InlineData(RotationAngle.Degrees180)]
    [InlineData(RotationAngle.Degrees270)]
    public void ToOriginal_ReversesToDisplay(RotationAngle angle)
    {
        var display = RotationMath.ToDisplay(1, 2, 3, 4, angle);
        var original = RotationMath.ToOriginal(display.X, display.Y, 3, 4, angle);

        Assert.Equal(1, original.X);
        Assert.Equal(2, original.Y);
    }

    [Theory]
    [InlineData(RotationAngle.Degrees0)]
    [InlineData(RotationAngle.Degrees90)]
    [InlineData(RotationAngle.Degrees180)]
    [InlineData(RotationAngle.Degrees270)]
    public void ToDisplay_MapsEveryCellInsideDisplayBounds(RotationAngle angle)
    {
        var displaySize = RotationMath.GetDisplaySize(3, 4, angle);

        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 3; x++)
            {
                var display = RotationMath.ToDisplay(x, y, 3, 4, angle);

                Assert.InRange(display.X, 0, displaySize.X - 1);
                Assert.InRange(display.Y, 0, displaySize.Y - 1);
                var original = RotationMath.ToOriginal(display.X, display.Y, 3, 4, angle);
                Assert.Equal((x, y), (original.X, original.Y));
            }
        }
    }
}
