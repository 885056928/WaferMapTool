using System.Globalization;
using System.IO;
using SkiaSharp;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rendering;
using WaferMap.Rules;

namespace WaferMap.Services;

public enum PngExportMode
{
    FullMap,
    CurrentView
}

public sealed record PngExportOptions
{
    public PngExportMode Mode { get; init; } = PngExportMode.FullMap;
    public RotationAngle Rotation { get; init; } = RotationAngle.Degrees0;
    public int Scale { get; init; } = 1;
    public bool IncludeStatistics { get; init; }
    public bool IncludeLegend { get; init; }
    public double ViewportZoom { get; init; } = 1;
    public double ViewportCenterX { get; init; }
    public double ViewportCenterY { get; init; }
    public int LogicalViewportWidth { get; init; }
    public int LogicalViewportHeight { get; init; }
    public WaferMapRenderOptions? RenderOptions { get; init; }
}

public static class PngExportService
{
    private const int BaseCellSize = 12;
    private const int BaseSidePanelWidth = 320;
    private const int BasePadding = 12;
    private const int MinimumHeight = 500;

    public static void Export(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation,
        int scale,
        bool includeStatistics,
        bool includeLegend)
    {
        Export(
            path,
            document,
            rules,
            new PngExportOptions
            {
                Mode = PngExportMode.FullMap,
                Rotation = rotation,
                Scale = scale,
                IncludeStatistics = includeStatistics,
                IncludeLegend = includeLegend
            });
    }

    public static void Export(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        PngExportOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Scale, 1);

        using var surface = options.Mode switch
        {
            PngExportMode.FullMap => CreateFullMapSurface(document, rules, options),
            PngExportMode.CurrentView => CreateCurrentViewSurface(document, rules, options),
            _ => throw new ArgumentOutOfRangeException(nameof(options.Mode))
        };

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("PNG encoding failed.");
        using var stream = File.Open(path, FileMode.Create, FileAccess.Write, FileShare.None);
        data.SaveTo(stream);
    }

    private static SKSurface CreateFullMapSurface(
        WaferMapDocument document,
        BinRuleSet rules,
        PngExportOptions options)
    {
        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, options.Rotation);
        var scale = options.Scale;
        var padding = BasePadding * scale;
        var mapWidth = checked(displaySize.X * BaseCellSize * scale + padding * 2);
        var desiredMapHeight = checked(displaySize.Y * BaseCellSize * scale + padding * 2);
        var statisticsWidth = options.IncludeStatistics ? BaseSidePanelWidth * scale : 0;
        var legendWidth = options.IncludeLegend ? GetLegendPanelWidth(rules, scale) : 0;
        var legendHeight = options.IncludeLegend ? GetLegendPanelHeight(rules, scale) : 0;
        var height = Math.Max(Math.Max(desiredMapHeight, MinimumHeight * scale), legendHeight);
        var width = checked(mapWidth + statisticsWidth + legendWidth);

        var surface = CreateSurface(width, height);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var renderOptions = options.RenderOptions ?? CreateRenderOptions(showCoordinates: false);
        var viewport = new ViewportState
        {
            Rotation = options.Rotation,
            Zoom = BaseCellSize * scale,
            CenterX = displaySize.X / 2d,
            CenterY = displaySize.Y / 2d,
            InvertX = renderOptions.InvertX,
            InvertY = renderOptions.InvertY
        };
        var renderer = new WaferMapRenderer();
        renderer.Draw(
            canvas,
            document,
            rules,
            viewport,
            renderOptions,
            new HashSet<int>(),
            new HashSet<int>(),
            -1,
            mapWidth,
            height);

        var panelX = mapWidth;
        if (options.IncludeStatistics)
        {
            DrawStatistics(canvas, panelX + padding, padding + 18 * scale, document, rules, scale);
            panelX += statisticsWidth;
        }

        if (options.IncludeLegend)
        {
            DrawLegend(canvas, panelX + padding, padding + 18 * scale, rules, scale);
        }

        return surface;
    }

    private static SKSurface CreateCurrentViewSurface(
        WaferMapDocument document,
        BinRuleSet rules,
        PngExportOptions options)
    {
        if (options.LogicalViewportWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Logical viewport width must be greater than zero.");
        }

        if (options.LogicalViewportHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Logical viewport height must be greater than zero.");
        }

        if (!double.IsFinite(options.ViewportZoom) || options.ViewportZoom <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Viewport zoom must be positive.");
        }

        if (!double.IsFinite(options.ViewportCenterX) || !double.IsFinite(options.ViewportCenterY))
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Viewport center must be finite.");
        }

        var scale = options.Scale;
        var mapWidth = checked(options.LogicalViewportWidth * scale);
        var mapHeight = checked(options.LogicalViewportHeight * scale);
        var statisticsWidth = options.IncludeStatistics ? BaseSidePanelWidth * scale : 0;
        var legendWidth = options.IncludeLegend ? GetLegendPanelWidth(rules, scale) : 0;
        var legendHeight = options.IncludeLegend ? GetLegendPanelHeight(rules, scale) : 0;
        var hasPanels = statisticsWidth > 0 || legendWidth > 0;
        var height = hasPanels
            ? Math.Max(Math.Max(mapHeight, MinimumHeight * scale), legendHeight)
            : mapHeight;
        var width = checked(mapWidth + statisticsWidth + legendWidth);
        var surface = CreateSurface(width, height);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var renderOptions = options.RenderOptions ?? CreateRenderOptions(showCoordinates: true);
        var viewport = new ViewportState
        {
            Rotation = options.Rotation,
            Zoom = options.ViewportZoom,
            CenterX = options.ViewportCenterX,
            CenterY = options.ViewportCenterY,
            InvertX = renderOptions.InvertX,
            InvertY = renderOptions.InvertY
        };
        var renderer = new WaferMapRenderer();

        canvas.Save();
        try
        {
            canvas.Scale(scale, scale);
            canvas.ClipRect(new SKRect(
                0,
                0,
                options.LogicalViewportWidth,
                options.LogicalViewportHeight));
            renderer.Draw(
                canvas,
                document,
                rules,
                viewport,
                renderOptions,
                new HashSet<int>(),
                new HashSet<int>(),
                -1,
                options.LogicalViewportWidth,
                options.LogicalViewportHeight,
                highlightedSymbol: null,
                categoryVisibility: renderOptions.CategoryVisibility);
        }
        finally
        {
            canvas.Restore();
        }

        var padding = BasePadding * scale;
        var panelX = mapWidth;
        if (options.IncludeStatistics)
        {
            DrawStatistics(canvas, panelX + padding, padding + 18 * scale, document, rules, scale);
            panelX += statisticsWidth;
        }

        if (options.IncludeLegend)
        {
            DrawLegend(canvas, panelX + padding, padding + 18 * scale, rules, scale);
        }

        return surface;
    }

    private static int GetLegendPanelWidth(BinRuleSet rules, int scale)
    {
        using var titleFont = new SKFont(SKTypeface.Default, 18 * scale);
        using var font = new SKFont(SKTypeface.Default, 14 * scale);
        var maximumTextWidth = titleFont.MeasureText("图例");

        foreach (var rule in GetVisibleLegendRules(rules))
        {
            var text = $"{rule.Symbol}  {rule.DisplayName}";
            maximumTextWidth = Math.Max(
                maximumTextWidth,
                26 * scale + font.MeasureText(text));
        }

        var requiredWidth = (int)Math.Ceiling(maximumTextWidth + BasePadding * 2 * scale);
        return Math.Max(BaseSidePanelWidth * scale, requiredWidth);
    }

    private static int GetLegendPanelHeight(BinRuleSet rules, int scale)
    {
        var entryCount = GetVisibleLegendRules(rules).Length;
        return checked((32 + entryCount * 28) * scale + BasePadding * 2 * scale);
    }

    private static BinRule[] GetVisibleLegendRules(BinRuleSet rules)
        => rules.Rules.Values
            .Where(rule => rule.IsVisible)
            .OrderBy(rule => rule.Symbol, StringComparer.Ordinal)
            .ToArray();

    private static SKSurface CreateSurface(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "PNG dimensions must be positive.");
        }

        return SKSurface.Create(new SKImageInfo(width, height))
            ?? throw new InvalidOperationException($"Unable to allocate a {width} x {height} PNG surface.");
    }

    private static WaferMapRenderOptions CreateRenderOptions(bool showCoordinates) => new()
    {
        BackgroundColor = "#FFFFFF",
        ShowGrid = true,
        ShowCoordinates = showCoordinates,
        ShowFlat = true,
        ShowNoDieCells = true
    };

    private static void DrawStatistics(
        SKCanvas canvas,
        float x,
        float y,
        WaferMapDocument document,
        BinRuleSet rules,
        int scale)
    {
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        using var textPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };
        using var titleFont = new SKFont(SKTypeface.Default, 18 * scale);
        using var font = new SKFont(SKTypeface.Default, 14 * scale);
        canvas.DrawText("统计", x, y, SKTextAlign.Left, titleFont, textPaint);

        var lines = new[]
        {
            $"Wafer: {document.Metadata.WaferId}",
            $"Pass: {statistics.PassCount}",
            $"Fail: {statistics.FailCount}",
            $"No die: {statistics.NoDieCount}",
            $"Yield: {statistics.YieldPercent.ToString("F2", CultureInfo.InvariantCulture)}%"
        };

        for (var index = 0; index < lines.Length; index++)
        {
            canvas.DrawText(
                lines[index],
                x,
                y + (34 + index * 24) * scale,
                SKTextAlign.Left,
                font,
                textPaint);
        }
    }

    private static void DrawLegend(
        SKCanvas canvas,
        float x,
        float y,
        BinRuleSet rules,
        int scale)
    {
        using var textPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };
        using var borderPaint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = new SKColor(0x66, 0x66, 0x66),
            StrokeWidth = scale,
            IsAntialias = true
        };
        using var titleFont = new SKFont(SKTypeface.Default, 18 * scale);
        using var font = new SKFont(SKTypeface.Default, 14 * scale);
        canvas.DrawText("图例", x, y, SKTextAlign.Left, titleFont, textPaint);

        var entries = GetVisibleLegendRules(rules);
        var rowTop = y + 24 * scale;

        for (var index = 0; index < entries.Length; index++)
        {
            var rule = entries[index];
            var itemY = rowTop + index * 28 * scale;
            var square = new SKRect(
                x,
                itemY,
                x + 18 * scale,
                itemY + 18 * scale);
            using var fillPaint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                Color = WaferMapRenderer.ParseColor(rule.ColorHex, SKColors.Gray),
                IsAntialias = false
            };
            canvas.DrawRect(square, fillPaint);
            canvas.DrawRect(square, borderPaint);
            canvas.DrawText(
                $"{rule.Symbol}  {rule.DisplayName}",
                x + 26 * scale,
                itemY + 15 * scale,
                SKTextAlign.Left,
                font,
                textPaint);
        }
    }
}
