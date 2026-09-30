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
    public int? PickingCurrent { get; private set; }
    public int PickingCount { get; private set; }
    public bool FailPicking { get; set; }
    public IReadOnlyList<int> PickingPath { get; private set; } = Array.Empty<int>();
    public void BeginPicking(IReadOnlyList<int> path)
    {
        if (FailPicking) throw new InvalidOperationException("Picking presenter failure");
        PickingPath = path.ToArray(); PickingCount = 0;
    }
    public void UpdatePicking(int pickedCount, int? currentIndex) { PickingCount = pickedCount; PickingCurrent = currentIndex; }
    public void ClearPicking() { PickingPath = Array.Empty<int>(); PickingCount = 0; PickingCurrent = null; }
    public IReadOnlyList<int> MovementPath { get; private set; } = Array.Empty<int>();
    public int MovementStep { get; private set; }
    public int? MovementA { get; private set; }
    public int? MovementB { get; private set; }
    public bool FailMovement { get; set; }
    public void SetMovementPath(IReadOnlyList<int> path, int? startIndex, int? endIndex)
    {
        if (FailMovement) throw new InvalidOperationException("Movement presenter failure");
        MovementPath = path.ToArray(); MovementStep = 0; MovementA = startIndex; MovementB = endIndex; ClearPicking();
    }
    public void UpdateMovementStep(int completedSteps) => MovementStep = completedSteps;
    public void ClearMovement() { MovementPath = Array.Empty<int>(); MovementStep = 0; MovementA = null; MovementB = null; }
    public void SetDocument(WaferMapDocument document, bool preserveViewport) { Document = document; Preserved = preserveViewport; }
    public void ApplyRules(BinRuleSet rules, BinCategoryVisibility visibility, string profileName) { }
    public void ApplyDisplayOptions(DisplayOptions options)
    {
        Display = options.Clone(); View = View with { InvertX = options.InvertX, InvertY = options.InvertY };
    }
    public IReadOnlyList<int> Selected { get; private set; } = Array.Empty<int>();
    public void SetSelection(IReadOnlyList<int> indices) => Selected = indices.ToArray();
    public void Select(params int[] indices) { Selected = indices; SelectionChanged?.Invoke(this, indices); }
    public void SetSearchMatches(IReadOnlyList<int> indices) => Matches = indices;
    public void SetHighlightedSymbol(string? symbol) => Highlight = symbol;
    public void Fit() => ViewportChanged?.Invoke(this, CaptureViewState());
    public void Rotate()
    {
        View = View with { Rotation = View.Rotation switch {
            RotationAngle.Degrees0 => RotationAngle.Degrees90,
            RotationAngle.Degrees90 => RotationAngle.Degrees180,
            RotationAngle.Degrees180 => RotationAngle.Degrees270,
            _ => RotationAngle.Degrees0 } };
        ViewportChanged?.Invoke(this, CaptureViewState());
    }
    public void CenterOnCell(int index) => Centered = index;
    public MapViewState View { get; set; } = new(RotationAngle.Degrees0, false, false, 12, 1, 0.5, 80, 40);
    public MapViewState CaptureViewState() => View;
    public void Hover(CellHoverInfo info) => CellHovered?.Invoke(this, info);
    public void Dispose() { }
}
