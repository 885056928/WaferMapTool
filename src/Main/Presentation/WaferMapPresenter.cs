using WaferMap.Configuration;
using WaferMap.Controls;
using WaferMap.Models;
using WaferMap.Rules;
namespace Main.Presentation;
internal sealed class WaferMapPresenter : IWaferMapPresenter
{
    private readonly WaferMapControl _control;
    private bool _disposed;
    public event EventHandler<IReadOnlyList<int>>? SelectionChanged;
    public event EventHandler<CellHoverInfo>? CellHovered;
    public event EventHandler<MapViewState>? ViewportChanged;
    public WaferMapPresenter(WaferMapControl control)
    {
        _control = control;
        control.SelectionChanged += OnSelection;
        control.CellHovered += OnHover;
        control.ViewportChanged += OnViewport;
    }
    private void Verify() { _control.VerifyAccess(); ObjectDisposedException.ThrowIf(_disposed, this); }
    public void SetDocument(WaferMapDocument document, bool preserveViewport)
    {
        Verify();
        if (preserveViewport) _control.ReplaceDocumentPreservingViewport(document);
        else _control.Document = document;
    }
    public void ApplyRules(BinRuleSet rules, BinCategoryVisibility visibility, string profileName)
    {
        Verify(); _control.Rules = rules; _control.CategoryVisibility = visibility;
        _control.ActiveProfileName = profileName; _control.RequestRender();
    }
    public void ApplyDisplayOptions(DisplayOptions options) { Verify(); _control.ApplyDisplayOptions(options); }
    public void SetSelection(IReadOnlyList<int> indices) { Verify(); _control.SelectedIndices = indices.ToHashSet(); }
    public void SetSearchMatches(IReadOnlyList<int> indices) { Verify(); _control.SearchMatches = indices.ToHashSet(); }
    public void SetHighlightedSymbol(string? symbol) { Verify(); _control.HighlightedSymbol = symbol; }
    public void BeginPicking(IReadOnlyList<int> path) { Verify(); _control.BeginPicking(path); }
    public void UpdatePicking(int pickedCount, int? currentIndex) { Verify(); _control.UpdatePicking(pickedCount, currentIndex); }
    public void ClearPicking() { Verify(); _control.ClearPicking(); }
    public void SetMovementPath(IReadOnlyList<int> path, int? startIndex, int? endIndex) { Verify(); _control.SetMovementPath(path, startIndex, endIndex); }
    public void UpdateMovementStep(int completedSteps) { Verify(); _control.UpdateMovementStep(completedSteps); }
    public void ClearMovement() { Verify(); _control.ClearMovement(); }
    public void Fit() { Verify(); _control.FitToView(); }
    public void Rotate() { Verify(); _control.RotateClockwise(); }
    public void CenterOnCell(int index) { Verify(); _control.CenterOnCell(index); }
    public MapViewState CaptureViewState()
    {
        Verify(); var v = _control.Viewport;
        return new(v.Rotation, v.InvertX, v.InvertY, v.Zoom, v.CenterX, v.CenterY,
            Math.Max(1, (int)Math.Round(_control.ActualWidth)), Math.Max(1, (int)Math.Round(_control.ActualHeight)));
    }
    private void OnSelection(object? sender, SelectionChangedEventArgs e) => SelectionChanged?.Invoke(this, e.CellIndices.ToArray());
    private void OnHover(object? sender, CellHoveredEventArgs e) => CellHovered?.Invoke(this,
        new(e.CellIndex, e.X, e.Y, e.DisplayX, e.DisplayY, e.Symbol, e.Category, e.DisplayName, e.IncludeInStatistics, e.ProfileName));
    private void OnViewport(object? sender, EventArgs e) => ViewportChanged?.Invoke(this, CaptureViewState());
    public void Dispose()
    {
        _control.VerifyAccess();
        if (_disposed) return;
        _control.SelectionChanged -= OnSelection; _control.CellHovered -= OnHover; _control.ViewportChanged -= OnViewport;
        _disposed = true;
    }
}
