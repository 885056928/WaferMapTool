using Main.ViewModels;
using WaferMap.Interaction;
using System.Windows.Input;
namespace MvvmRegression;
internal static class SelectionTests
{
    [Case("Selection")]
    public static void MultipleBoxesUnionAndControlClicksToggleSingleCells()
    {
        var selected = SelectionService.Combine(new HashSet<int> { 0,1 }, new[] { 1,3,4 }, false);
        Assert.That(selected.SequenceEqual(new[] { 0,1,3,4 }));
        selected = SelectionService.Combine(selected.ToHashSet(), new[] { 7 }, true);
        Assert.That(selected.SequenceEqual(new[] { 0,1,3,4,7 }));
        selected = SelectionService.Combine(selected.ToHashSet(), new[] { 1 }, true);
        Assert.That(selected.SequenceEqual(new[] { 0,3,4,7 }));
        Assert.That(WaferMapPointerGesture.GetStartAction(MouseButton.Left, 2, true) == WaferMapPointerAction.BoxSelect,
            "连续 Ctrl 点击不能被双击适应窗口吞掉");
        Assert.That(WaferMapPointerGesture.GetStartAction(MouseButton.Left, 2, false) == WaferMapPointerAction.FitToView);
    }

    [Case("Selection")]
    public static async Task InvertSynchronizesPresenterStatisticsAndBatchEdit()
    {
        using var f = new Fixture(); await f.Load("X:4\nY:1\n$ K $ K\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(0,2); vm.InvertSelectionCommand.Execute(null);
        Assert.That(f.Session.SelectedIndices.SequenceEqual(new[] { 1,3 }) && map.Selected.SequenceEqual(new[] { 1,3 }));
        Assert.That(f.Session.SelectionStatistics.FailCount == 2 && !f.Session.IsDirty);
        vm.InvertSelectionCommand.Execute(null); Assert.That(map.Selected.SequenceEqual(new[] { 0,2 }));
        vm.Editing.NewBinText = "Z"; vm.Editing.ApplyCommand.Execute(null);
        Assert.That(f.Session.CurrentDocument!.GetSymbol(0,0) == "Z" && f.Session.CurrentDocument.GetSymbol(2,0) == "Z"
            && f.Session.CurrentDocument.GetSymbol(1,0) == "K" && f.Session.CurrentDocument.GetSymbol(3,0) == "K");
    }

    [Case("Selection")]
    public static async Task EmptyAndFullSelectionsInvertAndPickingBlocksIt()
    {
        using var f = new Fixture(); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        Assert.That(!vm.InvertSelectionCommand.CanExecute(null));
        await f.Load("X:2\nY:1\n$ K\n");
        vm.InvertSelectionCommand.Execute(null); Assert.That(map.Selected.SequenceEqual(new[] { 0,1 }));
        vm.InvertSelectionCommand.Execute(null); Assert.That(map.Selected.Count == 0);
        vm.Picking.StartCommand.Execute(null); Assert.That(!vm.InvertSelectionCommand.CanExecute(null));
        vm.InvertSelectionCommand.Execute(null); Assert.That(map.Selected.Count == 0);
        vm.Picking.PauseCommand.Execute(null); Assert.That(!vm.InvertSelectionCommand.CanExecute(null));
        vm.Picking.EndCommand.Execute(null); Assert.That(vm.InvertSelectionCommand.CanExecute(null));
    }
}
