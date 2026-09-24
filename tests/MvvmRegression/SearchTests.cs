using Main.Infrastructure;
using Main.ViewModels;
namespace MvvmRegression;
internal static class SearchTests
{
    [Case("Search")]
    public static async Task EmptyResultsWrappingAndBusyState()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n");
        var map = new TestPresenter(); var state = new OperationState();
        using var vm = new SearchViewModel(f.Session, state, map);
        vm.SearchText = "missing"; vm.SearchCommand.Execute(null);
        Assert.That(!vm.NextCommand.CanExecute(null));
        vm.SearchText = "$"; vm.SearchCommand.Execute(null);
        Assert.That(map.Centered == 0 && map.Matches.Count == 2);
        vm.PreviousCommand.Execute(null); Assert.That(map.Centered == 2);
        vm.NextCommand.Execute(null); Assert.That(map.Centered == 0);
        vm.ToggleHighlightCommand.Execute("$"); Assert.That(map.Highlight == "$");
        using (state.TryEnter(OperationKind.Saving)) { vm.ClearCommand.Execute(null); Assert.That(map.Matches.Count == 2); }
        vm.Clear(); Assert.That(map.Matches.Count == 0);
    }
}
