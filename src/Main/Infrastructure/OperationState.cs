namespace Main.Infrastructure;
internal enum OperationKind { Idle, Confirming, Loading, Saving, Exporting, Picking, PathFinding, Moving }
internal sealed class OperationState : ObservableObject
{
    private OperationKind _kind;
    public OperationKind Kind => _kind;
    public bool IsIdle => _kind == OperationKind.Idle;
    public IDisposable? TryEnter(OperationKind kind)
    {
        if (!IsIdle) return null;
        if (kind == OperationKind.Idle) throw new ArgumentException("An operation must be active.", nameof(kind));
        Change(kind);
        return new Lease(this);
    }
    public void SetPhase(OperationKind kind)
    {
        if (IsIdle || kind == OperationKind.Idle) throw new InvalidOperationException("No active operation.");
        Change(kind);
    }
    private void Change(OperationKind kind)
    {
        if (SetProperty(ref _kind, kind, nameof(Kind))) RaisePropertyChanged(nameof(IsIdle));
    }
    private sealed class Lease(OperationState owner) : IDisposable
    {
        private OperationState? _owner = owner;
        public void Dispose() { var current = _owner; _owner = null; current?.Change(OperationKind.Idle); }
    }
}
