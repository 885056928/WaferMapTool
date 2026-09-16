using SkiaSharp;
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

        Assert.Equal(new SKColor(0x80, 0x12, 0x34, 0x56), color);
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

    private static void Draw(
        WaferMapDocument document,
        BinRuleSet rules,
        SKCanvas canvas,
        int width,
        int height,
        WaferMapRenderOptions options,
        string? highlightedSymbol = null)
    {
        var viewport = new WaferMap.Interaction.ViewportState
        {
            Zoom = 1,
            CenterX = width / 2d,
            CenterY = height / 2d
        };

        new WaferMapRenderer().Draw(
            canvas,
            document,
            rules,
            viewport,
            options,
            new HashSet<int>(),
            new HashSet<int>(),
            hoveredIndex: -1,
            logicalViewportWidth: width,
            logicalViewportHeight: height,
            highlightedSymbol);
    }

    private static WaferMapDocument CreateDocument(string[] symbols, ushort[] symbolIds)
        => new(
            new WaferMapMetadata("D", "L", "W", "bottom", null, null, symbolIds.Length, 1),
            symbols,
            symbolIds);

    private static BinRuleSet CreateRules(params BinRule[] rules)
        => BinRuleSet.CreateDefault().ReplaceRules(rules);
}
