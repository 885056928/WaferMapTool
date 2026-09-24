using Main.Infrastructure;
namespace MvvmRegression;
internal static class CommandTests
{
    [Case("Commands")]
    public static async Task AsyncRejectsReentryAndRestores()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0; var notifications = 0;
        var command = new AsyncRelayCommand(async () => { calls++; await release.Task; }, () => true, _ => {});
        command.CanExecuteChanged += (_, _) => notifications++;
        var pending = command.ExecuteAsync();
        await command.ExecuteAsync();
        Assert.That(calls == 1 && !command.CanExecute(null));
        release.SetResult(); await pending;
        Assert.That(command.CanExecute(null) && notifications == 2);
    }
    [Case("Commands")]
    public static async Task ExceptionRestoresAndICommandObserves()
    {
        var errors = new List<Exception>();
        var command = new AsyncRelayCommand(() => throw new IOException("expected"), () => true, errors.Add);
        await Assert.Throws<IOException>(() => command.ExecuteAsync());
        Assert.That(!command.IsExecuting);
        command.Execute(null);
        Assert.That(errors.Count == 1 && !command.IsExecuting);
    }
    [Case("Commands")]
    public static void DisabledAndWrongParametersDoNotExecute()
    {
        var calls = 0;
        new RelayCommand(() => calls++, () => false).Execute(null);
        var typed = new RelayCommand<string>(_ => calls++);
        typed.Execute(123); typed.Execute(null); typed.Execute("valid");
        Assert.That(calls == 1);
    }
    [Case("Commands")]
    public static void LeaseRestoresAndRejectsReentry()
    {
        var state = new OperationState(); var count = 0;
        state.PropertyChanged += (_, _) => count++;
        var lease = state.TryEnter(OperationKind.Confirming)!;
        Assert.That(!state.IsIdle && state.TryEnter(OperationKind.Loading) is null);
        state.SetPhase(OperationKind.Saving);
        lease.Dispose(); lease.Dispose();
        Assert.That(state.IsIdle && count == 6);
    }
}
