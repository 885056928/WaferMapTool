using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Printing;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using WaferMap.Views;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class WaferPrintServiceTests
{
    [Fact]
    public void CreateDocument_PlacesMetadataStatisticsLegendAndFooter()
    {
        RunInSta(() =>
        {
            var document = new TextWaferMapParser().Parse(
                "DEVICE : DEV-1\nLot No : LOT-1\nWAFERID : WAFER-1\nFLAT ZONE : down\nPASS : 1\nFAIL : 1\nX : 2\nY : 2\n\n$ K\n. $\n");
            var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

            var fixedDocument = WaferPrintService.CreateDocument(
                document,
                rules,
                RotationAngle.Degrees0,
                CreateA4(),
                landscape: false);

            Assert.Single(fixedDocument.Pages);
            var texts = GetVisuals<TextBlock>(fixedDocument.Pages[0])
                .Select(textBlock => textBlock.Text)
                .ToArray();

            Assert.Contains(texts, text => text.Contains("Wafer Map", StringComparison.Ordinal));
            Assert.Contains(texts, text => text.Contains("LOT-1", StringComparison.Ordinal));
            Assert.Contains(texts, text => text.Contains("WAFER-1", StringComparison.Ordinal));
            Assert.Contains(texts, text => text.Contains("Flat", StringComparison.Ordinal));
            Assert.Contains(texts, text => text.Contains("Pass", StringComparison.Ordinal));
            Assert.Contains(texts, text => text.Contains("K", StringComparison.Ordinal));
            Assert.Contains(texts, text => text.Contains("Page 1", StringComparison.Ordinal));

            var image = Assert.Single(GetVisuals<Image>(fixedDocument.Pages[0]));
            Assert.NotNull(image.Source);
            Assert.True(image.Width > 0);
            Assert.True(image.Height > 0);
        });
    }

    [Fact]
    public void CreateDocument_SplitsTallMapAcrossPagesWithoutOversizedImages()
    {
        RunInSta(() =>
        {
            var document = CreateDocument(8, 220);
            var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

            var fixedDocument = WaferPrintService.CreateDocument(
                document,
                rules,
                RotationAngle.Degrees0,
                CreateA4(),
                landscape: false);

            Assert.True(fixedDocument.Pages.Count > 1);
            foreach (var pageContent in fixedDocument.Pages)
            {
                var page = Assert.IsType<FixedPage>(pageContent.Child);
                var image = Assert.Single(GetVisuals<Image>(page));
                Assert.NotNull(image.Source);
                Assert.True(image.Width > 0);
                Assert.True(image.Height > 0);
                Assert.True(image.Width < page.Width);
                Assert.True(image.Height < page.Height);
            }
        });
    }

    [Fact]
    public void CreateDocument_LandscapeSwapsPageDimensions()
    {
        RunInSta(() =>
        {
            var document = CreateDocument(10, 10);
            var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

            var fixedDocument = WaferPrintService.CreateDocument(
                document,
                rules,
                RotationAngle.Degrees0,
                CreateA4(),
                landscape: true);

            var page = Assert.IsType<FixedPage>(Assert.Single(fixedDocument.Pages).Child);
            Assert.True(page.Width > page.Height);
        });
    }

    [Fact]
    public void ShowFor_OpensPreviewWithoutPrinting()
    {
        RunInSta(() =>
        {
            var application = new Application();
            try
            {
                var document = CreateDocument(10, 10);
                var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

                PrintPreviewWindow.ShowFor(document, rules, RotationAngle.Degrees0, owner: null);

                var window = application.Windows.OfType<PrintPreviewWindow>().Single();
                var viewer = Assert.Single(GetVisuals<DocumentViewer>(window));
                Assert.NotNull(viewer.Document);
                window.Close();
            }
            finally
            {
                application.Shutdown();
            }
        });
    }

    [Fact]
    public void CreateDocument_LegendSwatchesUseDiuCoordinatesAndAlignWithLabels()
    {
        RunInSta(() =>
        {
            var document = CreateDocument(2, 2);
            var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

            var fixedDocument = WaferPrintService.CreateDocument(
                document,
                rules,
                RotationAngle.Degrees0,
                CreateA4(),
                landscape: false);

            var page = Assert.IsType<FixedPage>(Assert.Single(fixedDocument.Pages).Child);
            var passColor = Assert.IsType<Color>(ColorConverter.ConvertFromString("#55B96A"));
            var swatch = Assert.Single(
                GetVisuals<Border>(page),
                border => border.Background is SolidColorBrush brush && brush.Color == passColor);
            var label = Assert.Single(
                GetVisuals<TextBlock>(page),
                text => text.Text.StartsWith("$  Pass", StringComparison.Ordinal));
            const double pixelToDiu = 96d / 88d;

            var swatchLeft = Canvas.GetLeft(swatch);
            var swatchTop = Canvas.GetTop(swatch);
            var labelLeft = Canvas.GetLeft(label);
            var labelTop = Canvas.GetTop(label);
            var legendLeft = page.Width - (40 + 180) * pixelToDiu;
            var legendRight = page.Width - 40 * pixelToDiu;

            Assert.InRange(labelLeft - swatchLeft, 20 * pixelToDiu - 0.01, 20 * pixelToDiu + 0.01);
            Assert.InRange(swatchTop - labelTop, 2 * pixelToDiu - 0.01, 2 * pixelToDiu + 0.01);
            Assert.True(swatchLeft >= legendLeft - 0.01);
            Assert.True(swatchLeft + swatch.Width <= legendRight + 0.01);
            Assert.Equal(14 * pixelToDiu, swatch.Width, precision: 6);
            Assert.Equal(14 * pixelToDiu, swatch.Height, precision: 6);
        });
    }

    private static WaferMapDocument CreateDocument(int width, int height)
    {
        var symbols = new[] { ".", "$", "K" };
        var ids = Enumerable.Range(0, width * height)
            .Select(index => (ushort)(index % symbols.Length))
            .ToArray();
        return new WaferMapDocument(
            new WaferMapMetadata("DEV-1", "LOT-1", "WAFER-1", "down", 1, 1, width, height),
            symbols,
            ids);
    }

    private static PageMediaSize CreateA4()
        => new(PageMediaSizeName.ISOA4, 793.7, 1122.5);

    private static IEnumerable<T> GetVisuals<T>(DependencyObject root)
        where T : DependencyObject
    {
        if (root is T match)
        {
            yield return match;
        }

        foreach (var childObject in LogicalTreeHelper.GetChildren(root))
        {
            if (childObject is not DependencyObject child)
            {
                continue;
            }

            foreach (var descendant in GetVisuals<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static void RunInSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
