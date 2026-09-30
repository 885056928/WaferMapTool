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
    private static readonly SKColor DefaultFailColor = new(0xD2, 0x4B, 0x45);
    private static readonly SKColor GridColor = new(0xD8, 0xDE, 0xE4, 0xB0);
    private static readonly SKColor CoordinateColor = new(0xD5, 0xDE, 0xE8);
    private static readonly SKColor FlatColor = new(0xE3, 0xE6, 0xE8);
    private static readonly SKColor SelectionColor = new(0xD8, 0xA2, 0x3A);
    private static readonly SKColor SearchColor = new(0x6C, 0xB7, 0xD6);
    private static readonly SKColor HoverColor = SKColors.White;
    private static readonly SKColor AxisBackgroundColor = new(0x11, 0x16, 0x1C, 0xE6);
    private static readonly SKColor AxisBorderColor = new(0x44, 0x54, 0x63);
    private static readonly SKColor AxisTickColor = new(0xE8, 0xEC, 0xF0);

    private readonly SKPaint _fillPaint = new() { Style = SKPaintStyle.Fill, IsAntialias = false };
    private readonly SKPaint _gridPaint = new() { Style = SKPaintStyle.Stroke, Color = GridColor, IsAntialias = false };
    private readonly SKPaint _axisTickPaint = new() { Style = SKPaintStyle.Stroke, Color = AxisTickColor, StrokeWidth = 1f, IsAntialias = false };
    private readonly SKPaint _selectionPaint = new() { Style = SKPaintStyle.Stroke, Color = SelectionColor, IsAntialias = false };
    private readonly SKPaint _searchPaint = new() { Style = SKPaintStyle.Stroke, Color = SearchColor, IsAntialias = false };
    private readonly SKPaint _hoverPaint = new() { Style = SKPaintStyle.Stroke, Color = HoverColor, IsAntialias = false };
    private readonly SKPaint _movementPaint = new() { Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
    private readonly SKFont _movementFont = new(SKTypeface.Default, 0.6f);
    private readonly SKPaint _flatPaint = new()
    {
        Style = SKPaintStyle.Stroke,
        Color = FlatColor,
        StrokeCap = SKStrokeCap.Round,
        IsAntialias = true
    };
    private readonly SKPaint _coordinatePaint = new() { Style = SKPaintStyle.Fill, Color = CoordinateColor, IsAntialias = true };
    private readonly SKPaint _axisBackgroundPaint = new() { Style = SKPaintStyle.Fill, Color = AxisBackgroundColor, IsAntialias = false };
    private readonly SKPaint _axisBorderPaint = new() { Style = SKPaintStyle.Stroke, Color = AxisBorderColor, StrokeWidth = 1f, IsAntialias = false };
    private readonly SKFont _coordinateFont = new(SKTypeface.Default, 10);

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
        BinCategoryVisibility? categoryVisibility = null,
        IReadOnlyDictionary<int, int>? pickingOrder = null,
        int pickedCount = 0,
        int? pickingCurrent = null,
        IReadOnlyList<int>? movementPath = null,
        IReadOnlyDictionary<int, int>? movementOrder = null,
        int movementStep = 0,
        int? movementA = null,
        int? movementB = null)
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
        _gridPaint.StrokeWidth = 1f / (float)viewport.Zoom;
        var borderWidth = Math.Max(0.04f, 2f / (float)viewport.Zoom);
        _selectionPaint.StrokeWidth = borderWidth;
        _searchPaint.StrokeWidth = borderWidth;
        _hoverPaint.StrokeWidth = borderWidth;

        canvas.Save();
        canvas.ClipRect(new SKRect((float)viewport.LeftInset, (float)viewport.TopInset, logicalViewportWidth, logicalViewportHeight));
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
                visibleBounds,
                pickingOrder,
                pickedCount,
                pickingCurrent);

            DrawMovement(canvas, document, viewport, visibleBounds, movementPath, movementOrder, movementStep, movementA, movementB);

            if (options.ShowFlat)
            {
                DrawFlatMarker(canvas, displaySize.X, displaySize.Y, viewport, invertX, invertY);
            }
        }
        finally
        {
            canvas.Restore();
        }

        if (options.ShowGrid && viewport.Zoom >= 4)
        {
            DrawGrid(canvas, viewport, visibleBounds, logicalViewportWidth, logicalViewportHeight);
        }

        if (options.ShowCoordinates)
        {
            DrawCoordinateAxes(canvas, viewport, displaySize.X, displaySize.Y, logicalViewportWidth, logicalViewportHeight, visibleBounds);
        }
    }

    private void DrawMovement(SKCanvas canvas, WaferMapDocument document, ViewportState viewport, SKRectI bounds,
        IReadOnlyList<int>? path, IReadOnlyDictionary<int, int>? order, int step, int? start, int? end)
    {
        if (order is null || (order.Count == 0 && start is null && end is null)) return;
        SKPoint Center(int index)
        {
            var display = RotationMath.ToDisplay(index % document.Width, index / document.Width, document.Width, document.Height,
                viewport.Rotation, viewport.InvertX, viewport.InvertY);
            return new SKPoint(display.X + 0.5f, display.Y + 0.5f);
        }
        _movementPaint.StrokeWidth = Math.Max(0.05f, 2.5f / (float)viewport.Zoom);
        if (path is { Count: > 0 })
        {
            var size = RotationMath.GetDisplaySize(document.Width, document.Height, viewport.Rotation);
            // 每帧只查可见网格的线段；边缘扩展一格以覆盖斜向进入视野的线段，不遍历完整路线。
            for (var y = Math.Max(0, bounds.Top - 1); y < Math.Min(size.Y, bounds.Bottom + 1); y++)
            for (var x = Math.Max(0, bounds.Left - 1); x < Math.Min(size.X, bounds.Right + 1); x++)
            {
                var original = RotationMath.ToOriginal(x, y, document.Width, document.Height, viewport.Rotation, viewport.InvertX, viewport.InvertY);
                var index = document.GetCellIndex(original.X, original.Y);
                if (!order.TryGetValue(index, out var ordinal) || ordinal + 1 >= path.Count) continue;
                _movementPaint.Color = ordinal < step ? SearchColor : SelectionColor;
                canvas.DrawLine(Center(index), Center(path[ordinal + 1]), _movementPaint);
            }
        }
        void Endpoint(int? index, string text, SKColor color)
        {
            if (index is not { } cell) return;
            var center = Center(cell);
            _fillPaint.Color = DefaultBackgroundColor; canvas.DrawCircle(center, 0.36f, _fillPaint);
            _movementPaint.Color = color; canvas.DrawCircle(center, 0.36f, _movementPaint);
            _fillPaint.Color = SKColors.White;
            canvas.DrawText(text, center.X, center.Y + 0.22f, SKTextAlign.Center, _movementFont, _fillPaint);
        }
        Endpoint(start, "A", new SKColor(0x7C, 0xB3, 0x42));
        Endpoint(end, start == end ? "A/B" : "B", new SKColor(0xCE, 0x93, 0xD8));
        if (path is { Count: > 0 })
        {
            _movementPaint.Color = SKColors.White;
            canvas.DrawCircle(Center(path[Math.Clamp(step, 0, path.Count - 1)]), 0.45f, _movementPaint);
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
        SKRectI visibleBounds,
        IReadOnlyDictionary<int, int>? pickingOrder,
        int pickedCount,
        int? pickingCurrent)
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
                var picked = pickingOrder is not null && pickingOrder.TryGetValue(cellIndex, out var order) && order < pickedCount;
                var current = cellIndex == pickingCurrent;
                if (!picked && !current && (!rule.IsVisible ||
                    !categoryVisibility.IsVisible(rule.Category) ||
                    (rule.Category == BinCategory.NoDie && !options.ShowNoDieCells)))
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
                // 模拟覆盖独立于 Bin、选区及搜索；普通导出未传入此状态。
                if (picked)
                {
                    _fillPaint.Color = new SKColor(0, 0, 0, 135);
                    canvas.DrawRect(rect, _fillPaint);
                    canvas.DrawLine(rect.Left, rect.Top, rect.Right, rect.Bottom, _searchPaint);
                    canvas.DrawLine(rect.Right, rect.Top, rect.Left, rect.Bottom, _searchPaint);
                }
                if (current) canvas.DrawRect(rect, _hoverPaint);
            }
        }
    }

    private void DrawGrid(
        SKCanvas canvas,
        ViewportState viewport,
        SKRectI visibleBounds,
        int viewportWidth,
        int viewportHeight)
    {
        _gridPaint.StrokeWidth = 1f;
        var leftAxis = (float)Math.Max(0, viewport.LeftInset);
        var topAxis = (float)Math.Max(0, viewport.TopInset);

        for (var displayX = visibleBounds.Left; displayX <= visibleBounds.Right; displayX++)
        {
            var x = (float)viewport.DisplayToScreen(displayX, 0, viewportWidth, viewportHeight).X;
            if (x < leftAxis || x > viewportWidth)
            {
                continue;
            }

            canvas.DrawLine(x, topAxis, x, viewportHeight, _gridPaint);
        }

        for (var displayY = visibleBounds.Top; displayY <= visibleBounds.Bottom; displayY++)
        {
            var y = (float)viewport.DisplayToScreen(0, displayY, viewportWidth, viewportHeight).Y;
            if (y < topAxis || y > viewportHeight)
            {
                continue;
            }

            canvas.DrawLine(leftAxis, y, viewportWidth, y, _gridPaint);
        }
    }

    private void DrawCoordinateAxes(
        SKCanvas canvas,
        ViewportState viewport,
        int displayWidth,
        int displayHeight,
        int viewportWidth,
        int viewportHeight,
        SKRectI visibleBounds)
    {
        if (displayWidth <= 0 || displayHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        var leftAxis = (float)Math.Max(0, viewport.LeftInset);
        var topAxis = (float)Math.Max(0, viewport.TopInset);
        if (leftAxis <= 0 || topAxis <= 0)
        {
            return;
        }

        var right = Math.Clamp(visibleBounds.Right, 0, displayWidth);
        var bottom = Math.Clamp(visibleBounds.Bottom, 0, displayHeight);
        var left = Math.Clamp(visibleBounds.Left, 0, displayWidth);
        var top = Math.Clamp(visibleBounds.Top, 0, displayHeight);

        canvas.DrawRect(0, 0, viewportWidth, topAxis, _axisBackgroundPaint);
        canvas.DrawRect(0, topAxis, leftAxis, viewportHeight - topAxis, _axisBackgroundPaint);
        canvas.DrawLine(leftAxis, 0, leftAxis, viewportHeight, _axisBorderPaint);
        canvas.DrawLine(0, topAxis, viewportWidth, topAxis, _axisBorderPaint);

        if (viewport.Zoom >= 4)
        {
            for (var displayX = left; displayX < right; displayX++)
            {
                var x = (float)viewport.DisplayToScreen(displayX, top, viewportWidth, viewportHeight).X;
                if (x < leftAxis || x > viewportWidth)
                {
                    continue;
                }

                canvas.DrawLine(x, topAxis - 5, x, topAxis, _axisTickPaint);
            }

            for (var displayY = top; displayY < bottom; displayY++)
            {
                var y = (float)viewport.DisplayToScreen(left, displayY, viewportWidth, viewportHeight).Y;
                if (y < topAxis || y > viewportHeight)
                {
                    continue;
                }

                canvas.DrawLine(leftAxis - 5, y, leftAxis, y, _axisTickPaint);
            }
        }

        var xTicks = CoordinateAxisTicks.CreateTicks(left, right, viewport.Zoom, minimumSpacing: 64);
        foreach (var tick in xTicks)
        {
            var x = (float)viewport.DisplayToScreen(tick + 0.5, top, viewportWidth, viewportHeight).X;
            if (x < leftAxis + 6 || x > viewportWidth - 8)
            {
                continue;
            }

            canvas.DrawText(tick.ToString(CultureInfo.InvariantCulture), x, 15, SKTextAlign.Center, _coordinateFont, _coordinatePaint);
        }

        var yTicks = CoordinateAxisTicks.CreateTicks(top, bottom, viewport.Zoom, minimumSpacing: 56);
        foreach (var tick in yTicks)
        {
            var y = (float)viewport.DisplayToScreen(left, tick + 0.5, viewportWidth, viewportHeight).Y;
            if (y < topAxis + 6 || y > viewportHeight - 8)
            {
                continue;
            }

            canvas.DrawText(tick.ToString(CultureInfo.InvariantCulture), leftAxis - 7, y + 4, SKTextAlign.Right, _coordinateFont, _coordinatePaint);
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
