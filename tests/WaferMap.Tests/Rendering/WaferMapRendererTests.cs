using SkiaSharp;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rendering;
using WaferMap.Rules;
using Xunit;

namespace WaferMap.Tests.Rendering;

public sealed class WaferMapRendererTests
{
    [Fact]
    public void ParseColor_ParsesSixDigitRgbHex()
    {
        var color = WaferMapRenderer.ParseColor("#123456", SKColors.Black);

        Assert.Equal(new SKColor(0x12, 0x34, 0x56), color);
    }

    [Fact]
    public void ParseColor_ParsesEightDigitArgbHex()
    {
        var color = WaferMapRenderer.ParseColor("#80123456", SKColors.Black);

        Assert.Equal(new SKColor(0x12, 0x34, 0x56, 0x80), color);
    }

    [Fact]
    public void ParseColor_InvalidHex_ReturnsFallback()
    {
        var fallback = new SKColor(1, 2, 3);

        var color = WaferMapRenderer.ParseColor("not-a-color", fallback);

        Assert.Equal(fallback, color);
    }

    [Fact]
    public void Draw_InvisibleRuleUsesBackground()
    {
        var document = CreateDocument(["K"], [0]);
        var rules = CreateRules(new BinRule
        {
            Symbol = "K",
            Category = BinCategory.Fail,
            ColorHex = "#FF0000",
            IsVisible = false
        });
        using var bitmap = new SKBitmap(new SKImageInfo(2, 2, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);

        Draw(document, rules, canvas, bitmap.Width, bitmap.Height, new WaferMapRenderOptions
        {
            BackgroundColor = "#000000",
            ShowGrid = false,
            ShowCoordinates = false,
            ShowFlat = false,
            CellGap = 0
        });

        Assert.Equal(new SKColor(0, 0, 0), bitmap.GetPixel(1, 1));
    }

    [Fact]
    public void Draw_HighlightedSymbol_FadesNonMatchingCells()
    {
        var document = CreateDocument(["K", "Y"], [0, 1]);
        var rules = CreateRules(
            new BinRule { Symbol = "K", Category = BinCategory.Fail, ColorHex = "#FF0000" },
            new BinRule { Symbol = "Y", Category = BinCategory.Fail, ColorHex = "#0000FF" });
        using var bitmap = new SKBitmap(new SKImageInfo(2, 1, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);

        Draw(document, rules, canvas, bitmap.Width, bitmap.Height, new WaferMapRenderOptions
        {
            BackgroundColor = "#00000000",
            ShowGrid = false,
            ShowCoordinates = false,
            ShowFlat = false,
            CellGap = 0
        }, highlightedSymbol: "K");

        Assert.Equal(255, bitmap.GetPixel(0, 0).Alpha);
        Assert.InRange(bitmap.GetPixel(1, 0).Alpha, 63, 65);
    }

    [Fact]
    public void Draw_CullsCellsOutsideVisibleBounds()
    {
        var document = CreateDocument(
            ["A", "B"],
            [0, 0, 0, 0, 0, 1, 0, 0],
            width: 8,
            height: 1);
        var rules = CreateRules(
            new BinRule { Symbol = "A", Category = BinCategory.Fail, ColorHex = "#0000FF" },
            new BinRule { Symbol = "B", Category = BinCategory.Fail, ColorHex = "#FF0000" });
        using var bitmap = new SKBitmap(new SKImageInfo(8, 1, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        var viewport = new ViewportState { Zoom = 1, CenterX = 1, CenterY = 0.5 };
        var options = CreatePixelTestOptions();

        DrawWithViewport(document, rules, canvas, viewport, 2, 1, options);

        Assert.Equal(new SKColor(0, 0, 255), bitmap.GetPixel(0, 0));
        Assert.Equal(new SKColor(0, 0, 0), bitmap.GetPixel(4, 0));
    }

    [Fact]
    public void Draw_RotatesDisplayCoordinatesBeforeLookup()
    {
        var document = CreateDocument(
            ["A", "B", "C", "D", "E", "F"],
            [0, 1, 2, 3, 4, 5],
            width: 2,
            height: 3);
        var rules = CreateRules(
            new BinRule { Symbol = "A", Category = BinCategory.Fail, ColorHex = "#FF0000" },
            new BinRule { Symbol = "B", Category = BinCategory.Fail, ColorHex = "#00FF00" },
            new BinRule { Symbol = "C", Category = BinCategory.Fail, ColorHex = "#0000FF" },
            new BinRule { Symbol = "D", Category = BinCategory.Fail, ColorHex = "#FFFF00" },
            new BinRule { Symbol = "E", Category = BinCategory.Fail, ColorHex = "#FF00FF" },
            new BinRule { Symbol = "F", Category = BinCategory.Fail, ColorHex = "#00FFFF" });
        using var bitmap = new SKBitmap(new SKImageInfo(3, 2, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        var viewport = new ViewportState
        {
            Rotation = RotationAngle.Degrees90,
            Zoom = 1,
            CenterX = 1.5,
            CenterY = 1
        };
        var options = CreatePixelTestOptions();

        DrawWithViewport(document, rules, canvas, viewport, 3, 2, options);

        Assert.Equal(new SKColor(255, 0, 255), bitmap.GetPixel(0, 0));
        Assert.Equal(new SKColor(0, 255, 0), bitmap.GetPixel(2, 1));
    }

    [Theory]
    [InlineData(RotationAngle.Degrees0, 0, 7, 8, 8)]
    [InlineData(RotationAngle.Degrees90, 0, 0, 2, 8)]
    [InlineData(RotationAngle.Degrees180, 0, 0, 8, 2)]
    [InlineData(RotationAngle.Degrees270, 7, 0, 8, 8)]
    public void Draw_FlatMarker_FollowsViewportRotation(
        RotationAngle rotation,
        int left,
        int top,
        int right,
        int bottom)
    {
        var document = CreateDocument(["A"], Enumerable.Repeat((ushort)0, 16).ToArray(), width: 4, height: 4);
        var rules = CreateRules(new BinRule { Symbol = "A", Category = BinCategory.Fail, ColorHex = "#000000" });
        using var bitmap = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        var viewport = new ViewportState { Rotation = rotation, Zoom = 1, CenterX = 2, CenterY = 2 };
        var options = CreatePixelTestOptions();
        options.ShowFlat = true;

        DrawWithViewport(document, rules, canvas, viewport, 8, 8, options);

        Assert.True(HasBrightPixel(bitmap, new SKRectI(left, top, right, bottom)));
    }

    [Fact]
    public void Draw_Grid_IsHiddenBelowFourXZoom()
    {
        using var bitmap = RenderSingleBlackCell(zoom: 3.99, showGrid: true, showCoordinates: false);

        Assert.Equal(0, CountNonBlackPixels(bitmap));
    }

    [Fact]
    public void Draw_Grid_IsDrawnAtFourXZoom()
    {
        using var bitmap = RenderSingleBlackCell(zoom: 4, showGrid: true, showCoordinates: false);

        Assert.True(CountNonBlackPixels(bitmap) > 0);
    }

    [Fact]
    public void Draw_Coordinates_AreHiddenBelowTwelveXZoom()
    {
        using var bitmap = RenderSingleBlackCell(zoom: 11.99, showGrid: false, showCoordinates: true);

        Assert.Equal(0, CountNonBlackPixels(bitmap));
    }

    [Fact]
    public void Draw_Coordinates_AreDrawnAtTwelveXZoom()
    {
        using var bitmap = RenderSingleBlackCell(zoom: 12, showGrid: false, showCoordinates: true);

        Assert.True(CountNonBlackPixels(bitmap) > 0);
    }
    private static void Draw(
        WaferMapDocument document,
        BinRuleSet rules,
        SKCanvas canvas,
        int width,
        int height,
        WaferMapRenderOptions options,
        string? highlightedSymbol = null)
    {
        var viewport = new ViewportState
        {
            Zoom = 1,
            CenterX = width / 2d,
            CenterY = height / 2d
        };

        DrawWithViewport(document, rules, canvas, viewport, width, height, options, highlightedSymbol);
    }

    private static void DrawWithViewport(
        WaferMapDocument document,
        BinRuleSet rules,
        SKCanvas canvas,
        ViewportState viewport,
        int logicalWidth,
        int logicalHeight,
        WaferMapRenderOptions options,
        string? highlightedSymbol = null)
    {
        new WaferMapRenderer().Draw(
            canvas,
            document,
            rules,
            viewport,
            options,
            new HashSet<int>(),
            new HashSet<int>(),
            hoveredIndex: -1,
            logicalViewportWidth: logicalWidth,
            logicalViewportHeight: logicalHeight,
            highlightedSymbol);
    }

    private static SKBitmap RenderSingleBlackCell(double zoom, bool showGrid, bool showCoordinates)
    {
        var document = CreateDocument(["A"], [0]);
        var rules = CreateRules(new BinRule { Symbol = "A", Category = BinCategory.Fail, ColorHex = "#000000" });
        var options = CreatePixelTestOptions();
        options.ShowGrid = showGrid;
        options.ShowCoordinates = showCoordinates;
        var viewport = new ViewportState { Zoom = zoom, CenterX = 0.5, CenterY = 0.5 };
        var bitmap = new SKBitmap(new SKImageInfo(32, 32, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);

        DrawWithViewport(document, rules, canvas, viewport, 32, 32, options);

        return bitmap;
    }

    private static int CountNonBlackPixels(SKBitmap bitmap)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Red != 0 || pixel.Green != 0 || pixel.Blue != 0)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool HasBrightPixel(SKBitmap bitmap, SKRectI region)
    {
        for (var y = region.Top; y < region.Bottom; y++)
        {
            for (var x = region.Left; x < region.Right; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Red > 150 && pixel.Green > 150 && pixel.Blue > 150)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static WaferMapRenderOptions CreatePixelTestOptions() => new()
    {
        BackgroundColor = "#000000",
        ShowGrid = false,
        ShowCoordinates = false,
        ShowFlat = false,
        CellGap = 0
    };

    private static WaferMapDocument CreateDocument(
        string[] symbols,
        ushort[] symbolIds,
        int? width = null,
        int? height = null)
        => new(
            new WaferMapMetadata(
                "D",
                "L",
                "W",
                "bottom",
                null,
                null,
                width ?? symbolIds.Length,
                height ?? 1),
            symbols,
            symbolIds);

    private static BinRuleSet CreateRules(params BinRule[] rules)
        => BinRuleSet.CreateDefault().ReplaceRules(rules);
}
