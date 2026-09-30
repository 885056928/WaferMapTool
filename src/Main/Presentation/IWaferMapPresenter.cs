using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Rules;
namespace Main.Presentation;
internal interface IWaferMapPresenter : IDisposable
{
    event EventHandler<IReadOnlyList<int>>? SelectionChanged;
    event EventHandler<CellHoverInfo>? CellHovered;
    event EventHandler<MapViewState>? ViewportChanged;
    void SetDocument(WaferMapDocument document, bool preserveViewport);
    void ApplyRules(BinRuleSet rules, BinCategoryVisibility visibility, string profileName);
    void ApplyDisplayOptions(DisplayOptions options);
    void SetSelection(IReadOnlyList<int> indices);
    void SetSearchMatches(IReadOnlyList<int> indices);
    void SetHighlightedSymbol(string? symbol);
    void BeginPicking(IReadOnlyList<int> path);
    void UpdatePicking(int pickedCount, int? currentIndex);
    void ClearPicking();
    void SetMovementPath(IReadOnlyList<int> path, int? startIndex, int? endIndex);
    void UpdateMovementStep(int completedSteps);
    void ClearMovement();
    void Fit();
    void Rotate();
    void CenterOnCell(int index);
    MapViewState CaptureViewState();
}
