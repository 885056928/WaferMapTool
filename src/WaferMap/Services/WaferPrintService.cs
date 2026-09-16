using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Printing;
using SkiaSharp;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rendering;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferPrintService
{
    private const double PrintDpi = 88;
    private const double WpfDpi = 96;
    private const double PixelToDiu = WpfDpi / PrintDpi;
    private const double MarginPixels = 40;
    private const double HeaderPixels = 140;
    private const double LegendPixels = 180;
    private const double FooterPixels = 24;
    private const double MaximumCellSizePixels = 16;
    private const double LegendRowPixels = 22;
    private const double LegendHeadingPixels = 28;

    private static readonly FontFamily LabelFontFamily = new("Microsoft YaHei UI, Segoe UI");

    public static FixedDocument CreateDocument(
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation,
        PageMediaSize pageSize,
        bool landscape)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(pageSize);

        if (document.Width <= 0 || document.Height <= 0)
        {
            throw new ArgumentException("The wafer map must contain at least one cell.", nameof(document));
        }

        var mediaWidth = landscape ? pageSize.Height.GetValueOrDefault() : pageSize.Width.GetValueOrDefault();
        var mediaHeight = landscape ? pageSize.Width.GetValueOrDefault() : pageSize.Height.GetValueOrDefault();
        if (!double.IsFinite(mediaWidth) || !double.IsFinite(mediaHeight) || mediaWidth <= 0 || mediaHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Paper dimensions must be positive.");
        }

        var pageWidthPixels = mediaWidth / WpfDpi * PrintDpi;
        var pageHeightPixels = mediaHeight / WpfDpi * PrintDpi;
        var mapAreaWidthPixels = pageWidthPixels - MarginPixels * 2 - LegendPixels;
        var mapAreaHeightPixels = pageHeightPixels - MarginPixels * 2 - HeaderPixels - FooterPixels;
        if (mapAreaWidthPixels <= 0 || mapAreaHeightPixels <= 0)
        {
            throw new InvalidOperationException("The selected paper size is too small to print the wafer map.");
        }

        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, rotation);
        var mapScale = Math.Max(
            0.01,
            Math.Min(MaximumCellSizePixels, mapAreaWidthPixels / displaySize.X));
        var rowsPerPage = Math.Max(1, (int)Math.Floor(mapAreaHeightPixels / mapScale));
        var mapPageCount = Math.Max(1, (int)Math.Ceiling(displaySize.Y / (double)rowsPerPage));
        var legendEntries = rules.Rules.Values
            .Concat(document.Symbols.Select(rules.GetRule))
            .GroupBy(rule => rule.Symbol, StringComparer.Ordinal)
            .Select(group => group.First())
            .Where(rule => rule.IsVisible)
            .OrderBy(rule => rule.Symbol, StringComparer.Ordinal)
            .ToArray();
        var legendRowsPerPage = Math.Max(
            1,
            (int)Math.Floor((mapAreaHeightPixels - LegendHeadingPixels) / LegendRowPixels));
        var legendPageCount = Math.Max(
            1,
            (int)Math.Ceiling(legendEntries.Length / (double)legendRowsPerPage));
        var pageCount = Math.Max(mapPageCount, legendPageCount);
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        var fixedDocument = new FixedDocument();

        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var fixedPage = new FixedPage
            {
                Width = mediaWidth,
                Height = mediaHeight,
                Background = Brushes.White
            };
            var pageCanvas = new Canvas
            {
                Width = mediaWidth,
                Height = mediaHeight,
                Background = Brushes.White
            };
            fixedPage.Children.Add(pageCanvas);

            DrawHeader(
                pageCanvas,
                document,
                statistics,
                pageWidthPixels,
                pageIndex + 1,
                pageCount);

            var mapStartRow = pageIndex * rowsPerPage;
            if (mapStartRow < displaySize.Y)
            {
                var mapRows = Math.Min(rowsPerPage, displaySize.Y - mapStartRow);
                var image = RenderMapSegment(
                    document,
                    rules,
                    rotation,
                    displaySize,
                    mapScale,
                    mapStartRow,
                    mapRows);
                var mapPixelWidth = image.Source.Width / PixelToDiu;
                var mapLeftPixels = MarginPixels + (mapAreaWidthPixels - mapPixelWidth) / 2d;
                Canvas.SetLeft(image, mapLeftPixels * PixelToDiu);
                Canvas.SetTop(image, (MarginPixels + HeaderPixels) * PixelToDiu);
                pageCanvas.Children.Add(image);
            }

            DrawLegend(
                pageCanvas,
                legendEntries,
                statistics,
                pageWidthPixels,
                legendRowsPerPage,
                pageIndex);

            DrawFooter(
                pageCanvas,
                document.Metadata.WaferId,
                pageWidthPixels,
                pageHeightPixels,
                pageIndex + 1,
                pageCount);

            fixedDocument.Pages.Add(new PageContent { Child = fixedPage });
        }

        return fixedDocument;
    }

    private static Image RenderMapSegment(
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation,
        CellCoordinate displaySize,
        double mapScale,
        int startRow,
        double segmentRows)
    {
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(displaySize.X * mapScale));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(segmentRows * mapScale));
        using var bitmap = new SKBitmap(new SKImageInfo(
            pixelWidth,
            pixelHeight,
            SKColorType.Bgra8888,
            SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            var viewport = new ViewportState
            {
                Rotation = rotation,
                Zoom = mapScale,
                CenterX = displaySize.X / 2d,
                CenterY = startRow + segmentRows / 2d
            };
            var renderer = new WaferMapRenderer();
            renderer.Draw(
                canvas,
                document,
                rules,
                viewport,
                new WaferMapRenderOptions
                {
                    BackgroundColor = "#FFFFFF",
                    ShowGrid = true,
                    ShowCoordinates = false,
                    ShowFlat = true,
                    ShowNoDieCells = true
                },
                new HashSet<int>(),
                new HashSet<int>(),
                -1,
                pixelWidth,
                pixelHeight);
        }

        var source = ConvertToBitmapSource(bitmap);
        var image = new Image
        {
            Source = source,
            Width = source.PixelWidth * PixelToDiu,
            Height = source.PixelHeight * PixelToDiu,
            Stretch = Stretch.Fill
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    private static BitmapSource ConvertToBitmapSource(SKBitmap bitmap)
    {
        var stride = bitmap.RowBytes;
        var byteCount = checked(stride * bitmap.Height);
        var pixels = new byte[byteCount];
        Marshal.Copy(bitmap.GetPixels(), pixels, 0, byteCount);

        var source = BitmapSource.Create(
            bitmap.Width,
            bitmap.Height,
            PrintDpi,
            PrintDpi,
            PixelFormats.Pbgra32,
            null,
            pixels,
            stride);
        source.Freeze();
        return source;
    }

    private static void DrawHeader(
        Canvas canvas,
        WaferMapDocument document,
        WaferMapStatistics statistics,
        double pageWidthPixels,
        int pageNumber,
        int pageCount)
    {
        var metadata = document.Metadata;
        var title = AddText(
            canvas,
            "Wafer Map",
            MarginPixels,
            MarginPixels,
            pageWidthPixels - MarginPixels * 2,
            22,
            FontWeights.SemiBold);
        title.Foreground = new SolidColorBrush(Color.FromRgb(0x11, 0x16, 0x1C));

        AddText(
            canvas,
            $"Device: {DisplayValue(metadata.Device)}    Lot No: {DisplayValue(metadata.LotNo)}    " +
            $"Wafer ID: {DisplayValue(metadata.WaferId)}    Flat: {DisplayValue(metadata.FlatZone)}",
            MarginPixels,
            MarginPixels + 30,
            pageWidthPixels - MarginPixels * 2 - LegendPixels,
            12,
            FontWeights.Normal);

        AddText(
            canvas,
            $"Statistics: Pass {statistics.PassCount:N0}    Fail {statistics.FailCount:N0}    " +
            $"No die {statistics.NoDieCount:N0}    Custom {statistics.CustomCount:N0}    " +
            $"Yield {statistics.YieldPercent.ToString("F2", CultureInfo.InvariantCulture)}%",
            MarginPixels,
            MarginPixels + 58,
            pageWidthPixels - MarginPixels * 2 - LegendPixels,
            12,
            FontWeights.Normal);

        AddText(
            canvas,
            $"Map: {document.Width} x {document.Height}    Header PASS: {DisplayCount(metadata.HeaderPass)}    " +
            $"Header FAIL: {DisplayCount(metadata.HeaderFail)}    Page {pageNumber}/{pageCount}",
            MarginPixels,
            MarginPixels + 86,
            pageWidthPixels - MarginPixels * 2 - LegendPixels,
            11,
            FontWeights.Normal);
    }

    private static void DrawLegend(
        Canvas canvas,
        IReadOnlyList<BinRule> entries,
        WaferMapStatistics statistics,
        double pageWidthPixels,
        int rowsPerPage,
        int pageIndex)
    {
        var leftPixels = pageWidthPixels - MarginPixels - LegendPixels;
        var topPixels = MarginPixels + HeaderPixels;
        AddText(
            canvas,
            "Legend / Bin counts",
            leftPixels,
            topPixels,
            LegendPixels,
            13,
            FontWeights.SemiBold);
        AddLine(
            canvas,
            leftPixels,
            topPixels + LegendHeadingPixels - 3,
            leftPixels + LegendPixels,
            topPixels + LegendHeadingPixels - 3);

        if (entries.Count == 0)
        {
            AddText(
                canvas,
                "No visible bins",
                leftPixels,
                topPixels + LegendHeadingPixels,
                LegendPixels,
                11,
                FontWeights.Normal);
            return;
        }

        var firstIndex = pageIndex * rowsPerPage;
        var lastIndex = Math.Min(entries.Count, firstIndex + rowsPerPage);
        for (var index = firstIndex; index < lastIndex; index++)
        {
            var rule = entries[index];
            var rowTop = topPixels + LegendHeadingPixels + (index - firstIndex) * LegendRowPixels;
            var swatch = new Border
            {
                Width = 14 * PixelToDiu,
                Height = 14 * PixelToDiu,
                Background = new SolidColorBrush(
                    ToMediaColor(WaferMapRenderer.ParseColor(rule.ColorHex, SKColors.Gray))),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(swatch, leftPixels * PixelToDiu);
            Canvas.SetTop(swatch, (rowTop + 2) * PixelToDiu);
            canvas.Children.Add(swatch);

            var count = statistics.BinCounts.TryGetValue(rule.Symbol, out var binCount) ? binCount : 0;
            AddText(
                canvas,
                $"{rule.Symbol}  {rule.DisplayName}  {count:N0}",
                leftPixels + 20,
                rowTop,
                LegendPixels - 20,
                11,
                FontWeights.Normal);
        }

        if (lastIndex < entries.Count)
        {
            AddText(
                canvas,
                $"More bins: {entries.Count - lastIndex:N0}",
                leftPixels,
                topPixels + LegendHeadingPixels + (lastIndex - firstIndex) * LegendRowPixels,
                LegendPixels,
                10,
                FontWeights.Normal);
        }
    }

    private static void DrawFooter(
        Canvas canvas,
        string waferId,
        double pageWidthPixels,
        double pageHeightPixels,
        int pageNumber,
        int pageCount)
    {
        var footerTop = pageHeightPixels - MarginPixels - FooterPixels;
        AddLine(
            canvas,
            MarginPixels,
            footerTop,
            pageWidthPixels - MarginPixels,
            footerTop);
        var footerText = $"Page {pageNumber} / {pageCount}    Wafer ID: {DisplayValue(waferId)}";
        AddText(
            canvas,
            footerText,
            MarginPixels,
            footerTop + 4,
            pageWidthPixels - MarginPixels * 2,
            10,
            FontWeights.Normal);
    }

    private static TextBlock AddText(
        Canvas canvas,
        string text,
        double leftPixels,
        double topPixels,
        double maxWidthPixels,
        double fontSizePixels,
        FontWeight fontWeight)
    {
        var fontFamily = LabelFontFamily;
        var typeface = new Typeface(fontFamily, FontStyles.Normal, fontWeight, FontStretches.Normal);
        var formattedText = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSizePixels * PixelToDiu,
            Brushes.Black,
            1.0);
        if (maxWidthPixels > 0 && double.IsFinite(maxWidthPixels))
        {
            formattedText.MaxTextWidth = maxWidthPixels * PixelToDiu;
        }

        var textBlock = new TextBlock
        {
            Text = formattedText.Text,
            FontFamily = fontFamily,
            FontSize = fontSizePixels * PixelToDiu,
            FontWeight = fontWeight,
            Foreground = Brushes.Black,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = maxWidthPixels * PixelToDiu,
            Width = maxWidthPixels * PixelToDiu
        };
        Canvas.SetLeft(textBlock, leftPixels * PixelToDiu);
        Canvas.SetTop(textBlock, topPixels * PixelToDiu);
        canvas.Children.Add(textBlock);
        return textBlock;
    }

    private static void AddLine(
        Canvas canvas,
        double x1Pixels,
        double y1Pixels,
        double x2Pixels,
        double y2Pixels)
    {
        var line = new System.Windows.Shapes.Line
        {
            X1 = x1Pixels * PixelToDiu,
            Y1 = y1Pixels * PixelToDiu,
            X2 = x2Pixels * PixelToDiu,
            Y2 = y2Pixels * PixelToDiu,
            Stroke = Brushes.Black,
            StrokeThickness = 1
        };
        canvas.Children.Add(line);
    }

    private static Color ToMediaColor(SKColor color)
        => Color.FromRgb(color.Red, color.Green, color.Blue);

    private static string DisplayValue(string value)
        => string.IsNullOrWhiteSpace(value) ? "-" : value;

    private static string DisplayCount(int? value)
        => value?.ToString("N0", CultureInfo.InvariantCulture) ?? "-";
}
