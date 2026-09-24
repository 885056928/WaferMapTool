using Main.ViewModels;
namespace MvvmRegression;
internal static class FileWorkflowTests
{
    [Case("Files")]
    public static async Task CancelAndDiscardOpening()
    {
        using var f = new Fixture(); await f.Load();
        f.Session.SetSelection(new[] { 0 }); f.Session.ChangeSelectedCellsBin("K");
        var original = f.Session.CurrentDocument; var dialogs = new Dialogs(); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), map, new());
        File.WriteAllText(f.File("next.txt"), "X:1\nY:1\n$\n");
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Cancel);
        await vm.OpenFileAsync(f.File("next.txt"));
        Assert.That(ReferenceEquals(original, f.Session.CurrentDocument) && vm.IsInteractionEnabled);
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Discard);
        await vm.OpenFileAsync(f.File("next.txt"));
        Assert.That(f.Session.CurrentDocument!.CellCount == 1 && !f.Session.IsDirty && !map.Preserved);
    }
    [Case("Files")]
    public static async Task SaveBeforeCloseAndCancelledOrFailedSave()
    {
        using var f = new Fixture(); await f.Load();
        f.Session.SetSelection(new[] { 0 }); f.Session.ChangeSelectedCellsBin("K");
        var dialogs = new Dialogs();
        using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), new TestPresenter(), new());
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Save); dialogs.Paths.Enqueue(null);
        Assert.That(!await vm.RequestCloseAsync() && f.Session.IsDirty);
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Save); dialogs.Paths.Enqueue(f.Root);
        Assert.That(!await vm.RequestCloseAsync() && dialogs.Errors.Count == 1 && vm.IsInteractionEnabled);
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Save); dialogs.Paths.Enqueue(f.File("saved.txt"));
        Assert.That(await vm.RequestCloseAsync() && !f.Session.IsDirty && File.Exists(f.File("saved.txt")));
    }
    [Case("Files")]
    public static async Task InvalidLoadKeepsDocumentAndConfirmationRejectsReentry()
    {
        using var f = new Fixture(); await f.Load();
        var dialogs = new Dialogs(); using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), new TestPresenter(), new());
        var original = f.Session.CurrentDocument;
        File.WriteAllText(f.File("bad.txt"), "bad");
        await vm.OpenFileAsync(f.File("bad.txt"));
        Assert.That(ReferenceEquals(original, f.Session.CurrentDocument) && vm.IsInteractionEnabled && dialogs.Errors.Count == 1);
        f.Session.SetSelection(new[] { 0 }); f.Session.ChangeSelectedCellsBin("K");
        var nestedRejected = false;
        dialogs.OnConfirmUnsaved = () => nestedRejected = !vm.RequestCloseAsync().GetAwaiter().GetResult();
        dialogs.Decisions.Enqueue(Main.Services.UnsavedDecision.Cancel);
        Assert.That(!await vm.RequestCloseAsync() && nestedRejected);
    }
    [Case("Files")]
    public static async Task CommitFailureBlocksCloseAndEditPreservesViewport()
    {
        using var f = new Fixture(); await f.Load(); var edits = new Edits { CanCommit = false }; var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), edits, map, new());
        Assert.That(!await vm.RequestCloseAsync());
        edits.CanCommit = true; map.Select(0); vm.Editing.NewBinText = "Z"; vm.Editing.ApplyCommand.Execute(null);
        Assert.That(map.Preserved && map.Document!.GetSymbol(0, 0) == "Z" && vm.SaveCommand.CanExecute(null));
    }
}
