namespace Main.Services;

/// <summary>Serializes exports and reports state on the caller's synchronization context.</summary>
internal sealed class BackgroundExportOperation
{
    private int _running;
    public bool IsRunning => Volatile.Read(ref _running) != 0;
    public event EventHandler? StateChanged;

    public async Task<bool> RunAsync(Action export)
    {
        ArgumentNullException.ThrowIfNull(export);
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0) return false;

        try
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
            await Task.Run(export);
            return true;
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
