using Main.Presentation;
using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Rules;
namespace MvvmRegression;
internal sealed class TestPresenter : IWaferMapPresenter
{
    public event EventHandler<IReadOnlyList<int>>? SelectionChanged;
    public event EventHandler<CellHoverInfo>? CellHovered;
    public event EventHandler<MapViewState>? ViewportChanged;
    public WaferMapDocument? Document { get; private set; }
    public bool Preserved { get; private set; }
    public int Centered { get; private set; } = -1;
    public IReadOnlyList<int> Matches { get; private set; } = Array.Empty<int>();
    public string? Highlight { get; private set; }
    public DisplayOptions? Display { get; private set; }
    public void SetDocument(WaferMapDocument document, bool preserveViewport) { Document = document; Preserved = preserveViewport; }
    public void ApplyRules(BinRuleSet rules, BinCategoryVisibility visibility, string profileName) { }
    public void ApplyDisplayOptions(DisplayOptions options) => Display = options.Clone();
    public void SetSelection(IReadOnlyList<int> indices) { }
    public void Select(params int[] indices) => SelectionChanged?.Invoke(this, indices);
    public void SetSearchMatches(IReadOnlyList<int> indices) => Matches = indices;
    public void SetHighlightedSymbol(string? symbol) => Highlight = symbol;
    public void Fit() => ViewportChanged?.Invoke(this, CaptureViewState());
    public void Rotate() => ViewportChanged?.Invoke(this, CaptureViewState());
    public void CenterOnCell(int index) => Centered = index;
    public MapViewState CaptureViewState() => new(RotationAngle.Degrees0, false, false, 12, 1, 0.5, 80, 40);
    public void Hover(CellHoverInfo info) => CellHovered?.Invoke(this, info);
    public void Dispose() { }
}
