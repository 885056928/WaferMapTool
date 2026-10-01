using Main.Infrastructure;
using Main.ViewModels;
namespace MvvmRegression;
internal static class SearchTests
{
    [Case("Search")]
    public static async Task EditingRefreshesAppliedQueryWithoutMovingViewportOrUsingDraft()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n");
        var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.Search.SearchText = "$"; vm.Search.SearchCommand.Execute(null);
        vm.Search.ToggleHighlightCommand.Execute("$");
        vm.Search.SearchText = "K"; // 尚未执行搜索的草稿不应替换已执行的查询。
        map.Select(new[] { 0 }); vm.Editing.NewBinText = "K"; vm.Editing.ApplyCommand.Execute(null);
        Assert.That(map.Matches.SequenceEqual(new[] { 2 }), "编辑后不得保留不匹配的芯片标记");
        Assert.That(map.Centered == 0 && map.Highlight == "$", "重新匹配不应自动平移或清除图例高亮");
        vm.Search.NextCommand.Execute(null); Assert.That(map.Centered == 2);
        map.Select(new[] { 2 }); vm.Editing.NewBinText = "K"; vm.Editing.ApplyCommand.Execute(null);
        Assert.That(map.Matches.Count == 0 && !vm.Search.NextCommand.CanExecute(null) && !vm.Search.PreviousCommand.CanExecute(null));
    }

    [Case("Search")]
    public static async Task RenamingRulesRefreshesMatchesAndKeepsNavigationAnchor()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n");
        var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.Search.SearchText = "Pass"; vm.Search.SearchCommand.Execute(null);
        vm.Search.NextCommand.Execute(null); Assert.That(map.Centered == 2);
        vm.Configuration.RuleRows.Single(row => row.Symbol == "K").DisplayName = "Pass Reject";
        Assert.That(map.Matches.SequenceEqual(new[] { 0, 1, 2 }) && map.Centered == 2);
        vm.Search.NextCommand.Execute(null); Assert.That(map.Centered == 0, "新增匹配不应改变当前导航锚点");
        vm.Configuration.RuleRows.Single(row => row.Symbol == "$").DisplayName = "Good";
        Assert.That(map.Matches.SequenceEqual(new[] { 1 }) && map.Centered == 0);
        vm.Search.PreviousCommand.Execute(null); Assert.That(map.Centered == 1);
    }

    [Case("Search")]
    public static async Task CoordinatesNamesAndEmptyQueries()
    {
        using var f = new Fixture(); await f.Load("X:2\nY:2\nA B\nB A\n");
        f.Session.RuleRows.Single(row => row.Symbol == "B").DisplayName = "Customer Reject";
        f.Session.ApplyRuleChanges();
        var map = new TestPresenter();
        using var vm = new SearchViewModel(f.Session, new(), map);
        foreach (var query in new[] { " 1, 0 ", "1;0" })
        {
            vm.SearchText = query; vm.SearchCommand.Execute(null);
            Assert.That(map.Matches.SequenceEqual(new[] { 1 }) && map.Centered == 1);
        }
        foreach (var query in new[] { " b ", "reject" })
        {
            vm.SearchText = query; vm.SearchCommand.Execute(null);
            Assert.That(map.Matches.SequenceEqual(new[] { 1, 2 }));
        }
        foreach (var query in new[] { "2,0", "999999999999999999999,0", "   " })
        {
            vm.SearchText = query; vm.SearchCommand.Execute(null);
            Assert.That(map.Matches.Count == 0 && !vm.NextCommand.CanExecute(null) && !vm.PreviousCommand.CanExecute(null));
        }
    }

    [Case("Search")]
    public static async Task ClearKeepsHighlightAndBusyBlocksNavigation()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n");
        var map = new TestPresenter(); var state = new OperationState();
        using var vm = new SearchViewModel(f.Session, state, map);
        vm.SearchText = "$"; vm.SearchCommand.Execute(null); vm.ToggleHighlightCommand.Execute("$");
        using (state.TryEnter(OperationKind.Exporting))
        {
            vm.NextCommand.Execute(null); vm.ToggleHighlightCommand.Execute("K");
            Assert.That(map.Centered == 0 && map.Highlight == "$" && !vm.SearchCommand.CanExecute(null));
        }
        vm.NextCommand.Execute(null); Assert.That(map.Centered == 2);
        vm.ClearCommand.Execute(null);
        Assert.That(vm.SearchText == "" && map.Matches.Count == 0 && map.Highlight == "$");
        vm.ToggleHighlightCommand.Execute("$"); Assert.That(map.Highlight is null);
    }

    [Case("Search")]
    public static async Task FailedOpenKeepsSearchAndSuccessfulOpenResetsIt()
    {
        using var f = new Fixture(); await f.Load(); var map = new TestPresenter(); var dialogs = new Dialogs();
        using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), map, new());
        vm.Search.SearchText = "$"; vm.Search.SearchCommand.Execute(null); vm.Search.ToggleHighlightCommand.Execute("$");
        File.WriteAllText(f.File("bad.txt"), "invalid");
        await vm.OpenFileAsync(f.File("bad.txt"));
        Assert.That(vm.Search.SearchText == "$" && map.Matches.Count == 1 && map.Highlight == "$");
        File.WriteAllText(f.File("next.txt"), "X:1\nY:1\nK\n");
        await vm.OpenFileAsync(f.File("next.txt"));
        Assert.That(vm.Search.SearchText == "" && map.Matches.Count == 0 && map.Highlight is null);
        Assert.That(!vm.Search.NextCommand.CanExecute(null));
    }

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
