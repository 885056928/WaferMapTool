using System.Windows.Input;
namespace Main.Infrastructure;
internal sealed class AsyncRelayCommand(Func<Task> execute, Func<bool> canExecute, Action<Exception> onError) : ICommand
{
    public bool IsExecuting { get; private set; }
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !IsExecuting && canExecute();
    public async Task ExecuteAsync()
    {
        if (!CanExecute(null)) return;
        IsExecuting = true;
        try { NotifyCanExecuteChanged(); await execute(); }
        finally { IsExecuting = false; NotifyCanExecuteChanged(); }
    }
    public async void Execute(object? parameter)
    {
        try { await ExecuteAsync(); } catch (Exception error) { onError(error); }
    }
    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
