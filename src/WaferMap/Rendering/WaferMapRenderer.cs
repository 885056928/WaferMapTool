using System.Globalization;
using SkiaSharp;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Rendering;

public sealed class WaferMapRenderer
{
    private static readonly SKColor DefaultBackgroundColor = new(0x11, 0x16, 0x1C);
    private static readonly SKColor DefaultNoDieColor = new(0x2A, 0x30, 0x38);
    private static readonly SKColor DefaultFailColor = new(0xD3, 0x2F, 0x2F);
    private static readonly SKColor GridColor = new(0x76, 0x86, 0x95, 0x78);
    private static readonly SKColor CoordinateColor = new(0xD5, 0xDE, 0xE8);
    private static readonly SKColor FlatColor = new(0xE8, 0xF0, 0xF7);
    private static readonly SKColor SelectionColor = new(0xFF, 0xB3, 0x00);
    private static readonly SKColor SearchColor = new(0x00, 0xE5, 0xFF);
    private static readonly SKColor HoverColor = SKColors.White;

    public void Draw(
        SKCanvas canvas,
        WaferMapDocument document,
        BinRuleSet rules,
        ViewportState viewport,
        WaferMapRenderOptions options,
        IReadOnlySet<int> selectedIndices,
        IReadOnlySet<int> searchMatches,
        int hoveredIndex,
        int logicalViewportWidth,
        int logicalViewportHeight,
        string? highlightedSymbol = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(viewport);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(selectedIndices);
        ArgumentNullException.ThrowIfNull(searchMatches);

        canvas.Clear(ParseColor(options.BackgroundColor, DefaultBackgroundColor));

        if (document.Width <= 0 || document.Height <= 0 || logicalViewportWidth <= 0 || logicalViewportHeight <= 0)
        {
            return;
        }

        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, viewport.Rotation);
        var visibleBounds = GetVisibleDisplayBounds(
            viewport,
            displaySize.X,
            displaySize.Y,
            logicalViewportWidth,
            logicalViewportHeight);
        if (visibleBounds.IsEmpty)
        {
            return;
        }

        var colorCache = BuildColorCache(rules, options);
        using var fillPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = false };
        using var gridPaint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = GridColor,
            IsAntialias = false
        };
        using var selectionPaint = CreateBorderPaint(SelectionColor);
        using var searchPaint = CreateBorderPaint(SearchColor);
        using var hoverPaint = CreateBorderPaint(HoverColor);
        var borderWidth = Math.Max(0.04f, 2f / (float)viewport.Zoom);
        selectionPaint.StrokeWidth = borderWidth;
        searchPaint.StrokeWidth = borderWidth;
        hoverPaint.StrokeWidth = borderWidth;
        using var flatPaint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = FlatColor,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        using var coordinatePaint = new SKPaint
        {
            Style = SKPaintStyle.Fill,
            Color = CoordinateColor,
            IsAntialias = true
        };
        using var coordinateFont = new SKFont(SKTypeface.Default, 9);

        canvas.Save();
        try
        {
            var matrix = viewport.CreateCanvasMatrix(logicalViewportWidth, logicalViewportHeight);
            canvas.Concat(in matrix);

            DrawCells(
                canvas,
                document,
                rules,
                viewport,
                options,
                colorCache,
                selectedIndices,
                searchMatches,
                hoveredIndex,
                highlightedSymbol,
                visibleBounds,
                fillPaint,
                selectionPaint,
                searchPaint,
                hoverPaint);

            if (options.ShowGrid && viewport.Zoom >= 4)
            {
                DrawGrid(canvas, visibleBounds, viewport.Zoom, gridPaint);
            }

            if (options.ShowCoordinates && viewport.Zoom >= 12)
            {
                DrawCoordinates(
                    canvas,
                    document,
                    viewport,
                    visibleBounds,
                    coordinatePaint,
                    coordinateFont);
            }

            if (options.ShowFlat)
            {
                DrawFlatMarker(canvas, displaySize.X, displaySize.Y, viewport, flatPaint);
            }
        }
        finally
        {
            canvas.Restore();
        }
    }

    public static SKColor ParseColor(string? hex, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        var valueSpan = hex.AsSpan().Trim();
        if (valueSpan.Length > 0 && valueSpan[0] == '#')
        {
            valueSpan = valueSpan[1..];
        }

        if (valueSpan.Length == 6 &&
            uint.TryParse(valueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return new SKColor(
                (byte)(rgb >> 16),
                (byte)(rgb >> 8),
                (byte)rgb);
        }

        if (valueSpan.Length == 8 &&
            uint.TryParse(valueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var argb))
        {
            return new SKColor(
                (byte)(argb >> 24),
                (byte)(argb >> 16),
                (byte)(argb >> 8),
                (byte)argb);
        }

        return fallback;
    }

    private static Dictionary<string, SKColor> BuildColorCache(
        BinRuleSet rules,
        WaferMapRenderOptions options)
    {
        var noDieFallback = ParseColor(options.NoDieColor, DefaultNoDieColor);
        var result = new Dictionary<string, SKColor>(rules.Rules.Count, StringComparer.Ordinal);

        foreach (var pair in rules.Rules)
        {
            result[pair.Key] = pair.Value.Category == BinCategory.NoDie
                ? noDieFallback
                : ParseColor(pair.Value.ColorHex, DefaultFailColor);
        }

        return result;
    }

    private static void DrawCells(
        SKCanvas canvas,
        WaferMapDocument document,
        BinRuleSet rules,
        ViewportState viewport,
        WaferMapRenderOptions options,
        IReadOnlyDictionary<string, SKColor> colorCache,
        IReadOnlySet<int> selectedIndices,
        IReadOnlySet<int> searchMatches,
        int hoveredIndex,
        string? highlightedSymbol,
        SKRectI visibleBounds,
        SKPaint fillPaint,
        SKPaint selectionPaint,
        SKPaint searchPaint,
        SKPaint hoverPaint)
    {
        var noDieFallback = ParseColor(options.NoDieColor, DefaultNoDieColor);
        var gap = (float)Math.Clamp(options.CellGap, 0, 0.95);
        var inset = gap / 2f;

        for (var displayY = visibleBounds.Top; displayY < visibleBounds.Bottom; displayY++)
        {
            for (var displayX = visibleBounds.Left; displayX < visibleBounds.Right; displayX++)
            {
                var original = RotationMath.ToOriginal(
                    displayX,
                    displayY,
                    document.Width,
                    document.Height,
                    viewport.Rotation);
                var cellIndex = document.GetCellIndex(original.X, original.Y);
                var symbol = document.Symbols[document.GetSymbolId(original.X, original.Y)];
                var rule = rules.GetRule(symbol);

                if (!rule.IsVisible || (rule.Category == BinCategory.NoDie && !options.ShowNoDieCells))
                {
                    continue;
                }

                if (!colorCache.TryGetValue(symbol, out var color))
                {
                    color = rule.Category == BinCategory.NoDie
                        ? noDieFallback
                        : ParseColor(rule.ColorHex, DefaultFailColor);
                }

                if (highlightedSymbol is not null)
                {
                    color = color.WithAlpha(
                        string.Equals(symbol, highlightedSymbol, StringComparison.Ordinal)
                            ? (byte)255
                            : (byte)64);
                }

                var rect = new SKRect(
                    displayX + inset,
                    displayY + inset,
                    displayX + 1 - inset,
                    displayY + 1 - inset);
                fillPaint.Color = color;
                canvas.DrawRect(rect, fillPaint);

                if (selectedIndices.Contains(cellIndex))
                {
                    canvas.DrawRect(rect, selectionPaint);
                }

                if (searchMatches.Contains(cellIndex))
                {
                    canvas.DrawRect(rect, searchPaint);
                }

                if (cellIndex == hoveredIndex)
                {
                    canvas.DrawRect(rect, hoverPaint);
                }
            }
        }
    }

    private static void DrawGrid(
        SKCanvas canvas,
        SKRectI visibleBounds,
        double zoom,
        SKPaint gridPaint)
    {
        gridPaint.StrokeWidth = Math.Max(0.25f, 1f / (float)zoom);

        for (var x = visibleBounds.Left; x <= visibleBounds.Right; x++)
        {
            canvas.DrawLine(x, visibleBounds.Top, x, visibleBounds.Bottom, gridPaint);
        }

        for (var y = visibleBounds.Top; y <= visibleBounds.Bottom; y++)
        {
            canvas.DrawLine(visibleBounds.Left, y, visibleBounds.Right, y, gridPaint);
        }
    }

    private static void DrawCoordinates(
        SKCanvas canvas,
        WaferMapDocument document,
        ViewportState viewport,
        SKRectI visibleBounds,
        SKPaint coordinatePaint,
        SKFont coordinateFont)
    {
        coordinateFont.Size = Math.Max(0.2f, 9f / (float)viewport.Zoom);
        var baselineOffset = coordinateFont.Size * 0.35f;

        for (var displayY = visibleBounds.Top; displayY < visibleBounds.Bottom; displayY++)
        {
            for (var displayX = visibleBounds.Left; displayX < visibleBounds.Right; displayX++)
            {
                var original = RotationMath.ToOriginal(
                    displayX,
                    displayY,
                    document.Width,
                    document.Height,
                    viewport.Rotation);
                canvas.DrawText(
                    $"{original.X},{original.Y}",
                    displayX + 0.5f,
                    displayY + 0.5f + baselineOffset,
                    SKTextAlign.Center,
                    coordinateFont,
                    coordinatePaint);
            }
        }
    }

    private static void DrawFlatMarker(
        SKCanvas canvas,
        int displayWidth,
        int displayHeight,
        ViewportState viewport,
        SKPaint flatPaint)
    {
        flatPaint.StrokeWidth = Math.Max(0.4f, 3f / (float)viewport.Zoom);
        var markerLength = Math.Max(1f, Math.Min(displayWidth, displayHeight) * 0.35f);
        var centerX = displayWidth / 2f;
        var centerY = displayHeight / 2f;
        var offset = 1.1f;

        switch (viewport.Rotation)
        {
            case RotationAngle.Degrees90:
                canvas.DrawLine(-offset, centerY - markerLength / 2f, -offset, centerY + markerLength / 2f, flatPaint);
                break;
            case RotationAngle.Degrees180:
                canvas.DrawLine(centerX - markerLength / 2f, -offset, centerX + markerLength / 2f, -offset, flatPaint);
                break;
            case RotationAngle.Degrees270:
                canvas.DrawLine(displayWidth + offset, centerY - markerLength / 2f, displayWidth + offset, centerY + markerLength / 2f, flatPaint);
                break;
            default:
                canvas.DrawLine(centerX - markerLength / 2f, displayHeight + offset, centerX + markerLength / 2f, displayHeight + offset, flatPaint);
                break;
        }
    }

    private static SKPaint CreateBorderPaint(SKColor color) => new()
    {
        Style = SKPaintStyle.Stroke,
        Color = color,
        StrokeWidth = 2,
        IsAntialias = false
    };

    private static SKRectI GetVisibleDisplayBounds(
        ViewportState viewport,
        int displayWidth,
        int displayHeight,
        int logicalViewportWidth,
        int logicalViewportHeight)
    {
        const int margin = 2;
        var corner1 = viewport.ScreenToDisplay(0, 0, logicalViewportWidth, logicalViewportHeight);
        var corner2 = viewport.ScreenToDisplay(logicalViewportWidth, 0, logicalViewportWidth, logicalViewportHeight);
        var corner3 = viewport.ScreenToDisplay(0, logicalViewportHeight, logicalViewportWidth, logicalViewportHeight);
        var corner4 = viewport.ScreenToDisplay(logicalViewportWidth, logicalViewportHeight, logicalViewportWidth, logicalViewportHeight);

        var minX = Math.Min(Math.Min(corner1.X, corner2.X), Math.Min(corner3.X, corner4.X));
        var minY = Math.Min(Math.Min(corner1.Y, corner2.Y), Math.Min(corner3.Y, corner4.Y));
        var maxX = Math.Max(Math.Max(corner1.X, corner2.X), Math.Max(corner3.X, corner4.X));
        var maxY = Math.Max(Math.Max(corner1.Y, corner2.Y), Math.Max(corner3.Y, corner4.Y));

        var left = Math.Max(0, (int)Math.Floor(minX) - margin);
        var top = Math.Max(0, (int)Math.Floor(minY) - margin);
        var right = Math.Min(displayWidth, (int)Math.Ceiling(maxX) + margin);
        var bottom = Math.Min(displayHeight, (int)Math.Ceiling(maxY) + margin);

        return right <= left || bottom <= top
            ? SKRectI.Empty
            : new SKRectI(left, top, right, bottom);
    }
}
