using Main.Infrastructure;
using Main.ViewModels;
namespace MvvmRegression;
internal static class DisplayTests
{
    [Case("Display")]
    public static async Task OptionsReachPresenterWithoutDirtyingDocument()
    {
        using var f = new Fixture(); await f.Load();
        var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.Configuration.ShowGrid = false;
        vm.Configuration.ShowCoordinates = false;
        vm.Configuration.ShowFlat = false;
        vm.Configuration.ShowNoDieCells = false;
        vm.Configuration.InvertX = true;
        vm.Configuration.InvertY = true;
        vm.Configuration.CellGapText = "0.25";
        var options = map.Display!;
        Assert.That(!options.ShowGrid && !options.ShowCoordinates && !options.ShowFlat && !options.ShowNoDieCells);
        Assert.That(options.InvertX && options.InvertY && options.CellGap == 0.25);
        Assert.That(!f.Session.IsDirty && !vm.SaveCommand.CanExecute(null), "显示修改不应改变地图内容");
    }

    [Case("Display")]
    public static async Task CategoryAndBinVisibilityCombineWithoutChangingTotals()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K K\n");
        using var vm = new ConfigurationViewModel(f.Session, new(), new Dialogs(), new Edits());
        vm.VisibleFail = false;
        Assert.That(f.Session.Statistics.FailCount == 2 && f.Session.FilteredStatistics.FailCount == 0);
        Assert.That(!vm.LegendItems.Single(item => item.Symbol == "K").IsVisible);
        vm.ToggleVisibilityCommand.Execute("K");
        vm.VisibleFail = true;
        Assert.That(f.Session.FilteredStatistics.FailCount == 0, "恢复分类可见性不应覆盖 Bin 自身的隐藏设置");
        vm.ToggleVisibilityCommand.Execute("K");
        Assert.That(f.Session.FilteredStatistics.FailCount == 2 && !f.Session.IsDirty);
    }

    [Case("Display")]
    public static void BusyAndRefreshDoNotPublishDisplayChanges()
    {
        using var f = new Fixture(); var state = new OperationState();
        using var vm = new ConfigurationViewModel(f.Session, state, new Dialogs(), new Edits());
        var changes = 0; vm.DisplayChanged += (_, _) => changes++;
        using (state.TryEnter(OperationKind.Exporting))
        {
            vm.ShowGrid = false;
            Assert.That(f.Session.ActiveDisplayOptions.ShowGrid && changes == 0);
        }
        vm.Refresh();
        Assert.That(vm.ShowGrid && changes == 0, "回填界面不能再次发布显示变更");
        vm.ShowGrid = false;
        Assert.That(!f.Session.ActiveDisplayOptions.ShowGrid && changes == 1);
    }

    [Case("Display")]
    public static void ProfileSwitchRestoresSavedDisplayOptions()
    {
        using var f = new Fixture();
        using var vm = new ConfigurationViewModel(f.Session, new(), new Dialogs(), new Edits());
        vm.InvertX = true; vm.CellGapText = "0.3";
        vm.SaveProfileCommand.Execute(null);
        vm.ProfileName = "Other"; vm.NewProfileCommand.Execute(null);
        Assert.That(!vm.InvertX && f.Session.ActiveDisplayOptions.CellGap == 0.08);
        vm.SelectedProfileName = "Default";
        Assert.That(vm.InvertX && f.Session.ActiveDisplayOptions.CellGap == 0.3);
        var reopened = new WaferMap.ViewModels.WaferMapSession(f.File("settings.json"));
        Assert.That(reopened.ActiveDisplayOptions.InvertX && reopened.ActiveDisplayOptions.CellGap == 0.3);
    }
}
