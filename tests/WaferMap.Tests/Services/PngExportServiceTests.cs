using SkiaSharp;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class PngExportServiceTests
{
    [Fact]
    public void Export_CreatesNonEmptyPng()
    {
        var path = CreateTempPath("map.png");
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        PngExportService.Export(
            path,
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 2,
            includeStatistics: true,
            includeLegend: true);

        Assert.True(File.Exists(path));
        Assert.True(new FileInfo(path).Length > 100);
        using var image = Decode(path);
        Assert.True(image.Width > 0);
        Assert.True(image.Height > 0);
    }

    [Fact]
    public void Export_FullMapConvenienceOverload_PreservesRotation()
    {
        var document = CreateDocument(40, 60);
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);
        var unrotatedPath = CreateTempPath("unrotated.png");
        var rotatedPath = CreateTempPath("rotated.png");

        PngExportService.Export(
            unrotatedPath,
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 1,
            includeStatistics: false,
            includeLegend: false);
        PngExportService.Export(
            rotatedPath,
            document,
            rules,
            RotationAngle.Degrees90,
            scale: 1,
            includeStatistics: false,
            includeLegend: false);

        using var unrotated = Decode(unrotatedPath);
        using var rotated = Decode(rotatedPath);
        Assert.True(unrotated.Height > unrotated.Width);
        Assert.True(rotated.Width > rotated.Height);
    }

    [Fact]
    public void Export_FullMapConvenienceOverload_UsesRequestedScale()
    {
        var document = CreateDocument(10, 10);
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);
        var singleScalePath = CreateTempPath("scale-1.png");
        var doubleScalePath = CreateTempPath("scale-2.png");

        PngExportService.Export(
            singleScalePath,
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 1,
            includeStatistics: false,
            includeLegend: false);
        PngExportService.Export(
            doubleScalePath,
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 2,
            includeStatistics: false,
            includeLegend: false);

        using var singleScale = Decode(singleScalePath);
        using var doubleScale = Decode(doubleScalePath);
        Assert.True(doubleScale.Width > singleScale.Width);
        Assert.True(doubleScale.Height > singleScale.Height);
    }

    [Fact]
    public void Export_OptionalPanels_IncreaseOutputIndependently()
    {
        var document = CreateDocument(10, 10);
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);
        var basePath = CreateTempPath("base.png");
        var statisticsPath = CreateTempPath("statistics.png");
        var legendPath = CreateTempPath("legend.png");
        var bothPath = CreateTempPath("both.png");

        ExportFullMap(basePath, document, rules, includeStatistics: false, includeLegend: false);
        ExportFullMap(statisticsPath, document, rules, includeStatistics: true, includeLegend: false);
        ExportFullMap(legendPath, document, rules, includeStatistics: false, includeLegend: true);
        ExportFullMap(bothPath, document, rules, includeStatistics: true, includeLegend: true);

        using var baseImage = Decode(basePath);
        using var statisticsImage = Decode(statisticsPath);
        using var legendImage = Decode(legendPath);
        using var bothImage = Decode(bothPath);
        Assert.True(statisticsImage.Width > baseImage.Width);
        Assert.True(legendImage.Width > baseImage.Width);
        Assert.True(bothImage.Width > statisticsImage.Width);
        Assert.True(bothImage.Width > legendImage.Width);
    }

    [Fact]
    public void Export_CurrentView_PreservesRotationAndScale()
    {
        var path = CreateTempPath("current-view.png");
        var document = CreateDocument(
            2,
            3,
            ["A", "B", "C", "D", "E", "F"],
            [0, 1, 2, 3, 4, 5]);
        var rules = BinRuleSet.CreateDefault().ReplaceRules(
        [
            CreateRule("A", "#FF0000"),
            CreateRule("B", "#00FF00"),
            CreateRule("C", "#0000FF"),
            CreateRule("D", "#FFFF00"),
            CreateRule("E", "#FF00FF"),
            CreateRule("F", "#00FFFF")
        ]);

        PngExportService.Export(
            path,
            document,
            rules,
            new PngExportOptions
            {
                Mode = PngExportMode.CurrentView,
                Rotation = RotationAngle.Degrees90,
                Scale = 2,
                IncludeStatistics = false,
                IncludeLegend = false,
                ViewportZoom = 1,
                ViewportCenterX = 1.5,
                ViewportCenterY = 1,
                LogicalViewportWidth = 3,
                LogicalViewportHeight = 2
            });

        using var image = Decode(path);
        Assert.Equal(6, image.Width);
        Assert.Equal(4, image.Height);
        Assert.Equal(new SKColor(255, 0, 0), image.GetPixel(5, 1));
    }

    [Fact]
    public void Export_CurrentView_SupportsOptionalPanels()
    {
        var document = CreateDocument(3, 2);
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);
        var basePath = CreateTempPath("current-base.png");
        var statisticsPath = CreateTempPath("current-statistics.png");
        var legendPath = CreateTempPath("current-legend.png");
        var bothPath = CreateTempPath("current-both.png");

        ExportCurrentView(basePath, document, rules, includeStatistics: false, includeLegend: false);
        ExportCurrentView(statisticsPath, document, rules, includeStatistics: true, includeLegend: false);
        ExportCurrentView(legendPath, document, rules, includeStatistics: false, includeLegend: true);
        ExportCurrentView(bothPath, document, rules, includeStatistics: true, includeLegend: true);

        using var baseImage = Decode(basePath);
        using var statisticsImage = Decode(statisticsPath);
        using var legendImage = Decode(legendPath);
        using var bothImage = Decode(bothPath);
        Assert.True(statisticsImage.Width > baseImage.Width);
        Assert.True(legendImage.Width > baseImage.Width);
        Assert.True(bothImage.Width > statisticsImage.Width);
        Assert.True(bothImage.Width > legendImage.Width);
    }

    [Fact]
    public void Export_RejectsNonPositiveScale()
    {
        var document = CreateDocument(1, 1);
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        Assert.Throws<ArgumentOutOfRangeException>(() => PngExportService.Export(
            CreateTempPath("invalid.png"),
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 0,
            includeStatistics: false,
            includeLegend: false));
    }

    private static void ExportFullMap(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        bool includeStatistics,
        bool includeLegend)
        => PngExportService.Export(
            path,
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 1,
            includeStatistics,
            includeLegend);

    private static void ExportCurrentView(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        bool includeStatistics,
        bool includeLegend)
        => PngExportService.Export(
            path,
            document,
            rules,
            new PngExportOptions
            {
                Mode = PngExportMode.CurrentView,
                Rotation = RotationAngle.Degrees0,
                Scale = 1,
                IncludeStatistics = includeStatistics,
                IncludeLegend = includeLegend,
                ViewportZoom = 1,
                ViewportCenterX = 1.5,
                ViewportCenterY = 1,
                LogicalViewportWidth = 3,
                LogicalViewportHeight = 2
            });

    private static SKBitmap Decode(string path)
    {
        using var stream = File.OpenRead(path);
        return SKBitmap.Decode(stream) ?? throw new InvalidDataException("PNG could not be decoded.");
    }

    private static BinRule CreateRule(string symbol, string colorHex) => new()
    {
        Symbol = symbol,
        Category = BinCategory.Fail,
        DisplayName = symbol,
        ColorHex = colorHex,
        IsVisible = true,
        IncludeInStatistics = true
    };

    private static WaferMapDocument CreateDocument(
        int width,
        int height,
        string[]? symbols = null,
        ushort[]? symbolIds = null)
    {
        symbols ??= ["$"];
        symbolIds ??= Enumerable.Repeat((ushort)0, width * height).ToArray();
        return new WaferMapDocument(
            new WaferMapMetadata("D", "L", "W", "bottom", null, null, width, height),
            symbols,
            symbolIds);
    }

    private static string CreateTempPath(string fileName)
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, fileName);
    }
}
