using Main.Infrastructure;
using Main.ViewModels;
namespace MvvmRegression;
internal static class EditingTests
{
    [Case("Editing")]
    public static async Task SelectionValidationAndEdit()
    {
        using var f = new Fixture(); await f.Load(); var state = new OperationState();
        using var vm = new EditingViewModel(f.Session, state, new Dialogs());
        Assert.That(!vm.ApplyCommand.CanExecute(null));
        f.Session.SetSelection(new[] { 0 }); vm.Refresh();
        vm.NewBinText = "a b"; Assert.That(!vm.ApplyCommand.CanExecute(null));
        vm.NewBinText = " "; Assert.That(!vm.ApplyCommand.CanExecute(null));
        vm.NewBinText = "K"; vm.ApplyCommand.Execute(null);
        Assert.That(f.Session.CurrentDocument!.GetSymbol(0, 0) == "K" && f.Session.IsDirty && vm.NewBinText == "");
        using var lease = state.TryEnter(OperationKind.Exporting);
        Assert.That(!vm.ApplyCommand.CanExecute(null));
    }
}
