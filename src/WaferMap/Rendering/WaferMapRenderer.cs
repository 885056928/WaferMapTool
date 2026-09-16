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

    private readonly SKPaint _fillPaint = new() { Style = SKPaintStyle.Fill, IsAntialias = false };
    private readonly SKPaint _gridPaint = new() { Style = SKPaintStyle.Stroke, Color = GridColor, IsAntialias = false };
    private readonly SKPaint _selectionPaint = new() { Style = SKPaintStyle.Stroke, Color = SelectionColor, IsAntialias = false };
    private readonly SKPaint _searchPaint = new() { Style = SKPaintStyle.Stroke, Color = SearchColor, IsAntialias = false };
    private readonly SKPaint _hoverPaint = new() { Style = SKPaintStyle.Stroke, Color = HoverColor, IsAntialias = false };
    private readonly SKPaint _flatPaint = new()
    {
        Style = SKPaintStyle.Stroke,
        Color = FlatColor,
        StrokeCap = SKStrokeCap.Round,
        IsAntialias = true
    };
    private readonly SKPaint _coordinatePaint = new() { Style = SKPaintStyle.Fill, Color = CoordinateColor, IsAntialias = true };
    private readonly SKFont _coordinateFont = new(SKTypeface.Default, 9);

    private BinRuleSet? _cachedRules;
    private int _cachedRulesRevision = -1;
    private int _cachedColorSignature;
    private string? _cachedNoDieColor;
    private Dictionary<string, SKColor>? _cachedColorCache;

    public void InvalidateCache()
    {
        _cachedRules = null;
        _cachedRulesRevision = -1;
        _cachedNoDieColor = null;
        _cachedColorCache = null;
    }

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
        string? highlightedSymbol = null,
        BinCategoryVisibility? categoryVisibility = null)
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

        var displaySize = RotationMath.GetDisplaySize(
            document.Width,
            document.Height,
            viewport.Rotation,
            viewport.InvertX,
            viewport.InvertY);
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

        var colorCache = GetColorCache(rules, options);
        var invertX = viewport.InvertX || options.InvertX;
        var invertY = viewport.InvertY || options.InvertY;
        _gridPaint.StrokeWidth = Math.Max(0.25f, 1f / (float)viewport.Zoom);
        var borderWidth = Math.Max(0.04f, 2f / (float)viewport.Zoom);
        _selectionPaint.StrokeWidth = borderWidth;
        _searchPaint.StrokeWidth = borderWidth;
        _hoverPaint.StrokeWidth = borderWidth;

        canvas.Save();
        try
        {
            var matrix = viewport.CreateCanvasMatrix(logicalViewportWidth, logicalViewportHeight);
            canvas.Concat(in matrix);

            var effectiveCategoryVisibility = categoryVisibility ?? options.CategoryVisibility ?? new BinCategoryVisibility();
            DrawCells(
                canvas,
                document,
                rules,
                viewport,
                options,
                invertX,
                invertY,
                colorCache,
                effectiveCategoryVisibility,
                selectedIndices,
                searchMatches,
                hoveredIndex,
                highlightedSymbol,
                visibleBounds);

            if (options.ShowGrid && viewport.Zoom >= 4)
            {
                DrawGrid(canvas, visibleBounds, viewport.Zoom);
            }

            if (options.ShowCoordinates && viewport.Zoom >= 12)
            {
                DrawCoordinates(canvas, document, viewport, visibleBounds, invertX, invertY);
            }

            if (options.ShowFlat)
            {
                DrawFlatMarker(canvas, displaySize.X, displaySize.Y, viewport, invertX, invertY);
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
                (byte)(argb >> 16),
                (byte)(argb >> 8),
                (byte)argb,
                (byte)(argb >> 24));
        }

        return fallback;
    }

    private Dictionary<string, SKColor> GetColorCache(
        BinRuleSet rules,
        WaferMapRenderOptions options)
    {
        var colorSignature = ComputeColorSignature(rules);
        if (_cachedColorCache is not null &&
            ReferenceEquals(_cachedRules, rules) &&
            _cachedRulesRevision == rules.Revision &&
            _cachedColorSignature == colorSignature &&
            string.Equals(_cachedNoDieColor, options.NoDieColor, StringComparison.Ordinal))
        {
            return _cachedColorCache;
        }

        var noDieFallback = ParseColor(options.NoDieColor, DefaultNoDieColor);
        var result = new Dictionary<string, SKColor>(rules.Rules.Count, StringComparer.Ordinal);
        foreach (var pair in rules.Rules)
        {
            result[pair.Key] = pair.Value.Category == BinCategory.NoDie
                ? noDieFallback
                : ParseColor(pair.Value.ColorHex, DefaultFailColor);
        }

        _cachedRules = rules;
        _cachedRulesRevision = rules.Revision;
        _cachedColorSignature = colorSignature;
        _cachedNoDieColor = options.NoDieColor;
        _cachedColorCache = result;
        return result;
    }

    private static int ComputeColorSignature(BinRuleSet rules)
    {
        var hash = new HashCode();
        foreach (var pair in rules.Rules)
        {
            hash.Add(pair.Key, StringComparer.Ordinal);
            hash.Add(pair.Value.Category);
            hash.Add(pair.Value.ColorHex ?? string.Empty, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
    private void DrawCells(
        SKCanvas canvas,
        WaferMapDocument document,
        BinRuleSet rules,
        ViewportState viewport,
        WaferMapRenderOptions options,
        bool invertX,
        bool invertY,
        IReadOnlyDictionary<string, SKColor> colorCache,
        BinCategoryVisibility categoryVisibility,
        IReadOnlySet<int> selectedIndices,
        IReadOnlySet<int> searchMatches,
        int hoveredIndex,
        string? highlightedSymbol,
        SKRectI visibleBounds)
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
                    viewport.Rotation,
                    invertX,
                    invertY);
                var cellIndex = document.GetCellIndex(original.X, original.Y);
                var symbol = document.Symbols[document.GetSymbolId(original.X, original.Y)];
                var rule = rules.GetRule(symbol);
                if (!rule.IsVisible ||
                    !categoryVisibility.IsVisible(rule.Category) ||
                    (rule.Category == BinCategory.NoDie && !options.ShowNoDieCells))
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
                _fillPaint.Color = color;
                canvas.DrawRect(rect, _fillPaint);

                if (selectedIndices.Contains(cellIndex))
                {
                    canvas.DrawRect(rect, _selectionPaint);
                }

                if (searchMatches.Contains(cellIndex))
                {
                    canvas.DrawRect(rect, _searchPaint);
                }

                if (cellIndex == hoveredIndex)
                {
                    canvas.DrawRect(rect, _hoverPaint);
                }
            }
        }
    }

    private void DrawGrid(SKCanvas canvas, SKRectI visibleBounds, double zoom)
    {
        _gridPaint.StrokeWidth = Math.Max(0.25f, 1f / (float)zoom);

        for (var x = visibleBounds.Left; x <= visibleBounds.Right; x++)
        {
            canvas.DrawLine(x, visibleBounds.Top, x, visibleBounds.Bottom, _gridPaint);
        }

        for (var y = visibleBounds.Top; y <= visibleBounds.Bottom; y++)
        {
            canvas.DrawLine(visibleBounds.Left, y, visibleBounds.Right, y, _gridPaint);
        }
    }

    private void DrawCoordinates(
        SKCanvas canvas,
        WaferMapDocument document,
        ViewportState viewport,
        SKRectI visibleBounds,
        bool invertX,
        bool invertY)
    {
        _coordinateFont.Size = Math.Max(0.2f, 9f / (float)viewport.Zoom);
        var baselineOffset = _coordinateFont.Size * 0.35f;

        for (var displayY = visibleBounds.Top; displayY < visibleBounds.Bottom; displayY++)
        {
            for (var displayX = visibleBounds.Left; displayX < visibleBounds.Right; displayX++)
            {
                var original = RotationMath.ToOriginal(
                    displayX,
                    displayY,
                    document.Width,
                    document.Height,
                    viewport.Rotation,
                    invertX,
                    invertY);
                canvas.DrawText(
                    $"{original.X},{original.Y}",
                    displayX + 0.5f,
                    displayY + 0.5f + baselineOffset,
                    SKTextAlign.Center,
                    _coordinateFont,
                    _coordinatePaint);
            }
        }
    }

    private void DrawFlatMarker(
        SKCanvas canvas,
        int displayWidth,
        int displayHeight,
        ViewportState viewport,
        bool invertX,
        bool invertY)
    {
        _flatPaint.StrokeWidth = Math.Max(0.4f, 3f / (float)viewport.Zoom);
        var markerLength = Math.Max(1f, Math.Min(displayWidth, displayHeight) * 0.35f);
        var centerX = displayWidth / 2f;
        var centerY = displayHeight / 2f;
        var offset = 1.1f;
        var side = viewport.Rotation switch
        {
            RotationAngle.Degrees90 => FlatSide.Left,
            RotationAngle.Degrees180 => FlatSide.Top,
            RotationAngle.Degrees270 => FlatSide.Right,
            _ => FlatSide.Bottom
        };

        if (invertX)
        {
            side = side switch
            {
                FlatSide.Left => FlatSide.Right,
                FlatSide.Right => FlatSide.Left,
                _ => side
            };
        }

        if (invertY)
        {
            side = side switch
            {
                FlatSide.Top => FlatSide.Bottom,
                FlatSide.Bottom => FlatSide.Top,
                _ => side
            };
        }

        switch (side)
        {
            case FlatSide.Left:
                canvas.DrawLine(-offset, centerY - markerLength / 2f, -offset, centerY + markerLength / 2f, _flatPaint);
                break;
            case FlatSide.Top:
                canvas.DrawLine(centerX - markerLength / 2f, -offset, centerX + markerLength / 2f, -offset, _flatPaint);
                break;
            case FlatSide.Right:
                canvas.DrawLine(displayWidth + offset, centerY - markerLength / 2f, displayWidth + offset, centerY + markerLength / 2f, _flatPaint);
                break;
            default:
                canvas.DrawLine(centerX - markerLength / 2f, displayHeight + offset, centerX + markerLength / 2f, displayHeight + offset, _flatPaint);
                break;
        }
    }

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

    private enum FlatSide
    {
        Left,
        Top,
        Right,
        Bottom
    }
}
