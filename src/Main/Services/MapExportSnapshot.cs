using WaferMap.Models;
using WaferMap.Rendering;
using WaferMap.Rules;
using WaferMap.Services;

namespace Main.Services;

/// <summary>Owned data captured on the UI thread; workers never read live window state.</summary>
internal sealed class MapExportSnapshot
{
    private readonly WaferMapDocument _document;
    private readonly BinRuleSet _rules;
    private readonly PngExportOptions _options;

    public MapExportSnapshot(WaferMapDocument document, BinRuleSet rules, PngExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(options);
        _document = new WaferMapDocument(
            document.Metadata with
            {
                AdditionalHeaders = new Dictionary<string, string>(document.Metadata.AdditionalHeaders)
            },
            document.Symbols,
            document.CellSymbolIds.ToArray(),
            document.Format);
        _rules = rules.Clone();
        var render = options.RenderOptions;
        _options = options with
        {
            RenderOptions = render is null ? null : new WaferMapRenderOptions
            {
                ShowGrid = render.ShowGrid,
                ShowCoordinates = render.ShowCoordinates,
                ShowFlat = render.ShowFlat,
                ShowNoDieCells = render.ShowNoDieCells,
                CellGap = render.CellGap,
                InvertX = render.InvertX,
                InvertY = render.InvertY,
                BackgroundColor = render.BackgroundColor,
                NoDieColor = render.NoDieColor,
                CategoryVisibility = new BinCategoryVisibility
                {
                    NoDie = render.CategoryVisibility.NoDie,
                    Pass = render.CategoryVisibility.Pass,
                    Fail = render.CategoryVisibility.Fail,
                    Custom = render.CategoryVisibility.Custom
                }
            }
        };
    }

    public void ExportCsv(string path) => CsvExportService.Export(
        path, _document, _rules, _options.Rotation,
        _options.RenderOptions?.InvertX ?? false,
        _options.RenderOptions?.InvertY ?? false,
        _options.RenderOptions?.CategoryVisibility);

    public void ExportPng(string path) => PngExportService.Export(path, _document, _rules, _options);
}
