using Main.Infrastructure;
using Main.ViewModels;
using WaferMap.Models;
using WaferMap.Services;
using WaferMap.Interaction;
namespace MvvmRegression;
internal static class PickingTests
{
    [Case("Picking")]
    public static async Task DelayedTicksKeepElapsedRateAndPublishOnlyOneVisualUpdate()
    {
        using var f = new Fixture(); await f.Load("X:6\nY:1\n$ $ $ $ $ $\n"); var map = new TestPresenter();
        using var vm = new PickingSimulationViewModel(f.Session, new(), map, new Dialogs(), () => true);
        vm.IntervalText = "20"; vm.StartCommand.Execute(null);
        var properties = new List<string?>(); vm.PropertyChanged += (_, e) => properties.Add(e.PropertyName);
        var commands = 0; vm.StartCommand.CanExecuteChanged += (_, _) => commands++;
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(19)); Assert.That(vm.PickedCount == 0);
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(65));
        Assert.That(vm.PickedCount == 3 && map.PickingCurrent == 3 && map.Centered == 3);
        Assert.That(properties.Count(name => name == nameof(vm.PickedCount)) == 1 && commands == 0);
        Assert.That(!properties.Contains(nameof(vm.FirstCellText)) && !properties.Contains(nameof(vm.ValidationText)));
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(79)); Assert.That(vm.PickedCount == 3);
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(80)); Assert.That(vm.PickedCount == 4);
        vm.PauseCommand.Execute(null); vm.AdvanceElapsed(TimeSpan.FromMilliseconds(500)); Assert.That(vm.PickedCount == 4);
        vm.ResumeCommand.Execute(null); vm.AdvanceElapsed(TimeSpan.FromMilliseconds(100)); Assert.That(vm.PickedCount == 5);
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(200)); Assert.That(vm.PickedCount == 6 && vm.StatusText == "已完成");
    }
    [Case("Picking")]
    public static async Task AutomaticCenterDefaultsOnAndCanToggleWithoutChangingProgress()
    {
        using var f = new Fixture(); await f.Load("X:4\nY:1\n$ $ $ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        Assert.That(vm.Picking.AutoCenter);
        vm.Picking.IntervalText = "10000";
        vm.Picking.AutoCenter = false; vm.Picking.StartCommand.Execute(null);
        Assert.That(map.Centered == -1 && map.PickingCurrent == 0);
        vm.Picking.Advance(); Assert.That(map.Centered == -1 && vm.Picking.PickedCount == 1);
        vm.Picking.AutoCenter = true; Assert.That(map.Centered == 1 && vm.Picking.PickedCount == 1);
        vm.Picking.Advance(); Assert.That(map.Centered == 2);
        vm.Picking.PauseCommand.Execute(null); vm.Picking.AutoCenter = false;
        vm.Picking.ResumeCommand.Execute(null); vm.Picking.Advance();
        Assert.That(map.Centered == 2 && map.PickingCurrent == 3);
        vm.Picking.Advance(); Assert.That(vm.Picking.StatusText == "已完成" && map.Centered == 2);
        vm.Picking.ResetCommand.Execute(null); Assert.That(!vm.Picking.AutoCenter);
    }
    [Case("Picking")]
    public static async Task ManualFirstUsesOnlyPathSuffixAndSurvivesReset()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:2\n$ $ $\n$ $ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        Assert.That(!vm.Picking.SetFirstCellCommand.CanExecute(null));
        map.Select(0,1); Assert.That(!vm.Picking.SetFirstCellCommand.CanExecute(null));
        map.Select(4); vm.Picking.SetFirstCellCommand.Execute(null);
        Assert.That(vm.Picking.TotalCount == 2);
        vm.Picking.IntervalText = "10000"; vm.Picking.StartCommand.Execute(null);
        Assert.That(map.PickingPath.SequenceEqual(new[] { 4,3 }) && map.PickingCurrent == 4);
        Assert.That(!vm.Picking.SetFirstCellCommand.CanExecute(null) && !vm.Picking.UseAutomaticFirstCommand.CanExecute(null));
        vm.Picking.Advance(); vm.Picking.Advance(); Assert.That(vm.Picking.StatusText == "已完成");
        vm.Picking.ResetCommand.Execute(null); Assert.That(vm.Picking.TotalCount == 2);
        vm.Picking.UseAutomaticFirstCommand.Execute(null); Assert.That(vm.Picking.TotalCount == 6);
    }

    [Case("Picking")]
    public static async Task ManualFirstTracksDisplayOrderAndRejectsExcludedBin()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(1); Assert.That(!vm.Picking.SetFirstCellCommand.CanExecute(null));
        map.Select(2); vm.Picking.SetFirstCellCommand.Execute(null); Assert.That(vm.Picking.TotalCount == 1);
        vm.Configuration.InvertX = true;
        Assert.That(vm.Picking.TotalCount == 2 && vm.Picking.FirstCellText.Contains("显示 X: 0"));
        vm.Picking.Bins.Single(bin => bin.Symbol == "$").IsSelected = false;
        Assert.That(!vm.Picking.StartCommand.CanExecute(null) && vm.Picking.ValidationText.Contains("首颗"));
        await f.Load("X:2\nY:1\n$ $\n");
        Assert.That(vm.Picking.TotalCount == 2 && !vm.Picking.UseAutomaticFirstCommand.CanExecute(null));
    }
    [Case("Picking")]
    public static async Task ResetClearsProgressAndMarksWithoutChangingOptionsOrDocument()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        var document = f.Session.CurrentDocument;
        vm.Picking.Corner = PickingCorner.TopRight; vm.Picking.IntervalText = "10000";
        vm.Picking.StartCommand.Execute(null); vm.Picking.Advance();
        Assert.That(!vm.Picking.ResetCommand.CanExecute(null));
        vm.Picking.PauseCommand.Execute(null); vm.Picking.ResetCommand.Execute(null);
        Assert.That(vm.Picking.PickedCount == 1 && vm.Picking.IsActive);
        vm.Picking.EndCommand.Execute(null); vm.Picking.ResetCommand.Execute(null);
        Assert.That(vm.Picking.PickedCount == 0 && vm.Picking.RemainingCount == 2 && vm.Picking.StatusText == "待开始");
        Assert.That(map.PickingPath.Count == 0 && map.PickingCount == 0 && map.PickingCurrent is null);
        Assert.That(vm.Picking.Corner == PickingCorner.TopRight && vm.Picking.IntervalText == "10000"
            && vm.Picking.Bins.Single(bin => bin.Symbol == "$").IsSelected);
        Assert.That(ReferenceEquals(document, f.Session.CurrentDocument) && !f.Session.IsDirty && vm.Picking.StartCommand.CanExecute(null));
        vm.Picking.StartCommand.Execute(null); vm.Picking.Advance(); vm.Picking.Advance();
        Assert.That(vm.Picking.PickedCount == 1, "经过未勾选的 K 芯片只移动，不计为挑料");
        vm.Picking.Advance();
        Assert.That(vm.Picking.StatusText == "已完成");
        vm.Picking.ResetCommand.Execute(null); Assert.That(vm.Picking.PickedCount == 0 && map.PickingPath.Count == 0);
    }

    [Case("Picking")]
    public static async Task EveryDisplayTransformRespectsBothAxesAndAllCorners()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:2\n$ $ $\n$ $ $\n");
        var wide = new[] { new[] { 0,1,2,5,4,3 }, new[] { 2,1,0,3,4,5 }, new[] { 3,4,5,2,1,0 }, new[] { 5,4,3,0,1,2 },
            new[] { 0,3,4,1,2,5 }, new[] { 2,5,4,1,0,3 }, new[] { 3,0,1,4,5,2 }, new[] { 5,2,1,4,3,0 } };
        var tall = new[] { new[] { 0,1,3,2,4,5 }, new[] { 1,0,2,3,5,4 }, new[] { 4,5,3,2,0,1 }, new[] { 5,4,2,3,1,0 },
            new[] { 0,2,4,5,3,1 }, new[] { 1,3,5,4,2,0 }, new[] { 4,2,0,1,3,5 }, new[] { 5,3,1,0,2,4 } };
        foreach (var rotation in Enum.GetValues<RotationAngle>())
        foreach (var invertX in new[] { false, true })
        foreach (var invertY in new[] { false, true })
        {
            var size = RotationMath.GetDisplaySize(3, 2, rotation);
            var expected = size.X == 3 ? wide : tall;
            var caseIndex = 0;
            foreach (var axis in Enum.GetValues<PickingAxis>())
            foreach (var corner in Enum.GetValues<PickingCorner>())
            {
                var path = PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, new[] { "$" }, axis, corner, rotation, invertX, invertY);
                var displayIndices = path.Select(index => RotationMath.ToDisplay(index % 3, index / 3, 3, 2, rotation, invertX, invertY))
                    .Select(cell => cell.Y * size.X + cell.X);
                Assert.That(displayIndices.SequenceEqual(expected[caseIndex++]), $"{rotation}/{invertX}/{invertY}/{axis}/{corner}");
            }
        }
    }

    [Case("Picking")]
    public static async Task PanAndZoomKeepFinishedProgressAndDirectionChangesClearIt()
    {
        using var f = new Fixture(); await f.Load("X:2\nY:1\n$ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.Picking.StartCommand.Execute(null); vm.Picking.Advance(); vm.Picking.EndCommand.Execute(null);
        map.View = map.View with { Zoom = 5, CenterX = 1.5 }; map.Fit();
        Assert.That(vm.Picking.PickedCount == 1 && vm.Picking.StatusText == "已结束");
        vm.RotateCommand.Execute(null);
        Assert.That(vm.Picking.PickedCount == 0 && vm.Picking.StatusText == "待开始");
    }

    [Case("Picking")]
    public static async Task DisplayTransformsDetermineSnakeStartAndOrder()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:2\n$ $ $\n$ $ $\n");
        var cases = new[] {
            (RotationAngle.Degrees0, true, false, new[] { 2,1,0,3,4,5 }),
            (RotationAngle.Degrees0, false, true, new[] { 3,4,5,2,1,0 }),
            (RotationAngle.Degrees90, false, false, new[] { 3,0,1,4,5,2 }),
            (RotationAngle.Degrees180, false, false, new[] { 5,4,3,0,1,2 }),
            (RotationAngle.Degrees270, false, false, new[] { 2,5,4,1,0,3 }) };
        foreach (var (rotation, invertX, invertY, expected) in cases)
        {
            var path = PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, new[] { "$" },
                PickingAxis.Rows, PickingCorner.TopLeft, rotation, invertX, invertY);
            Assert.That(path.SequenceEqual(expected), $"{rotation}/{invertX}/{invertY}");
        }
    }

    [Case("Picking")]
    public static async Task RotationAndMirrorRefreshPreviewAndDisplayCoordinates()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:2\n$ $ $\n$ $ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.RotateCommand.Execute(null);
        Assert.That(vm.Picking.FirstCellText.Contains("原始 X: 0  Y: 1"));
        vm.Picking.StartCommand.Execute(null); Assert.That(map.PickingCurrent == 3);
        vm.Picking.PauseCommand.Execute(null);
        Assert.That(vm.Picking.CurrentCellText.Contains("显示 X: 0  Y: 0"));
        vm.Picking.EndCommand.Execute(null);
        vm.Configuration.InvertX = true;
        Assert.That(vm.Picking.FirstCellText.Contains("原始 X: 0  Y: 0"));
        vm.Picking.StartCommand.Execute(null); Assert.That(map.PickingCurrent == 0);
    }

    [Case("Picking")]
    public static async Task PointerSelectionDuringPickingCannotChangeLaterEditTarget()
    {
        using var f = new Fixture(); await f.Load(); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(0); vm.Picking.StartCommand.Execute(null);
        map.Select(1);
        Assert.That(map.Selected.SequenceEqual(f.Session.SelectedIndices) && map.Selected.SequenceEqual(new[] { 0 }));
        vm.Picking.PauseCommand.Execute(null); map.Select(1);
        Assert.That(map.Selected.SequenceEqual(new[] { 0 }));
        vm.Picking.EndCommand.Execute(null); vm.Editing.NewBinText = "Z"; vm.Editing.ApplyCommand.Execute(null);
        Assert.That(f.Session.CurrentDocument!.GetSymbol(0, 0) == "Z" && f.Session.CurrentDocument.GetSymbol(1, 0) == "K");
    }

    [Case("Picking")]
    public static async Task UnchangedRuleCommitPreservesEndedProgress()
    {
        using var f = new Fixture(); await f.Load("X:2\nY:1\n$ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.Picking.StartCommand.Execute(null); vm.Picking.Advance(); vm.Picking.EndCommand.Execute(null);
        vm.Configuration.CommitRules();
        Assert.That(vm.Picking.PickedCount == 1 && vm.Picking.StatusText == "已结束" && map.PickingCount == 1,
            "无变化的规则提交不能清除本轮查看进度");
    }

    [Case("Picking")]
    public static async Task NewFileDefaultsUseItsFinalImportedCategories()
    {
        using var f = new Fixture(); await f.Load();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), new TestPresenter(), new());
        File.WriteAllText(f.File("customer.txt"), "Column Count:2\nRow Count:1\nBinInformation:3, 1, PASS\nBinInformation:$, 1, FAIL\nRow Data:3$\n");
        await vm.OpenFileAsync(f.File("customer.txt"));
        Assert.That(vm.Picking.Bins.Single(bin => bin.Symbol == "3").IsSelected, "默认勾选必须使用新文件最终 Pass 定义");
        Assert.That(!vm.Picking.Bins.Single(bin => bin.Symbol == "$").IsSelected);
        Assert.That(vm.Picking.TotalCount == 1 && vm.Picking.FirstCellText.Contains("Bin: 3"));
    }

    [Case("Picking")]
    public static async Task SingleRowColumnAndFilteredVisibilityStillHaveValidFirstCells()
    {
        using var f = new Fixture();
        foreach (var text in new[] { "X:3\nY:1\n$ K $\n", "X:1\nY:3\n$\nK\n$\n" })
        {
            await f.Load(text);
            f.Session.CurrentRules.GetRule("$").IsVisible = false;
            f.Session.SetCategoryVisible(BinCategory.Pass, false);
            foreach (var axis in Enum.GetValues<PickingAxis>())
            foreach (var corner in Enum.GetValues<PickingCorner>())
            {
                var path = PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, new[] { "$" }, axis, corner);
                Assert.That(path.Count == 2 && path.Order().SequenceEqual(new[] { 0,2 }));
            }
        }
    }

    [Case("Picking")]
    public static async Task CommitFailureAndPresenterFailureDoNotLeakBusyState()
    {
        using var f = new Fixture(); await f.Load(); var state = new OperationState(); var dialogs = new Dialogs();
        var map = new TestPresenter();
        using (var blocked = new PickingSimulationViewModel(f.Session, state, map, dialogs, () => false))
        {
            blocked.StartCommand.Execute(null);
            Assert.That(state.IsIdle && !blocked.IsActive && map.PickingPath.Count == 0);
        }
        using var vm = new PickingSimulationViewModel(f.Session, state, map, dialogs, () => true);
        map.FailPicking = true; vm.StartCommand.Execute(null);
        Assert.That(state.IsIdle && !vm.IsActive && dialogs.Errors.Count == 1);
        map.FailPicking = false; vm.StartCommand.Execute(null);
        Assert.That(vm.IsActive); vm.EndCommand.Execute(null); Assert.That(state.IsIdle);
    }

    [Case("Picking")]
    public static async Task MainWorkflowLocksEditsButKeepsSimulationControlsAvailable()
    {
        using var f = new Fixture(); await f.Load(); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        vm.Search.SearchText = "$"; vm.Search.SearchCommand.Execute(null);
        vm.Picking.StartCommand.Execute(null);
        Assert.That(vm.IsInteractionEnabled && !vm.IsEditingEnabled);
        Assert.That(!vm.OpenCommand.CanExecute(null) && !vm.RotateCommand.CanExecute(null) && !vm.ExportPngCommand.CanExecute(null));
        Assert.That(!vm.Configuration.NewProfileCommand.CanExecute(null) && !vm.Search.SearchCommand.CanExecute(null));
        Assert.That(vm.Picking.PauseCommand.CanExecute(null) && vm.Picking.EndCommand.CanExecute(null));
        Assert.That(!await vm.RequestCloseAsync() && vm.Picking.IsActive);
        vm.Picking.PauseCommand.Execute(null);
        Assert.That(!vm.IsEditingEnabled && vm.Picking.ResumeCommand.CanExecute(null));
        Assert.That(map.Matches.Count == 1, "模拟不能覆盖搜索结果");
        vm.Picking.EndCommand.Execute(null);
        Assert.That(vm.IsEditingEnabled && vm.OpenCommand.CanExecute(null));
        File.WriteAllText(f.File("next.txt"), "X:1\nY:1\nK\n");
        await vm.OpenFileAsync(f.File("next.txt"));
        Assert.That(vm.Picking.TotalCount == 0 && !vm.Picking.StartCommand.CanExecute(null) && map.PickingPath.Count == 0);
    }

    [Case("Picking")]
    public static async Task PauseResumeEndAndRestartKeepCountsAndLeaseCorrect()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n");
        var map = new TestPresenter(); var state = new OperationState();
        using var vm = new PickingSimulationViewModel(f.Session, state, map, new Dialogs(), () => true);
        Assert.That(vm.Bins.Single(bin => bin.Symbol == "$").IsSelected && !vm.Bins.Single(bin => bin.Symbol == "K").IsSelected);
        Assert.That(vm.TotalCount == 2 && vm.FirstCellText.Contains("X: 0"));
        vm.StartCommand.Execute(null);
        Assert.That(state.Kind == OperationKind.Picking && map.PickingCurrent == 0);
        vm.Advance(); vm.PauseCommand.Execute(null); vm.Advance();
        Assert.That(vm.PickedCount == 1 && map.PickingCurrent == 1 && !state.IsIdle);
        vm.ResumeCommand.Execute(null); vm.Advance();
        Assert.That(vm.PickedCount == 1 && map.PickingCurrent == 2 && vm.CurrentCellText.Contains("待挑料"));
        vm.Advance();
        Assert.That(vm.PickedCount == 2 && vm.RemainingCount == 0 && state.IsIdle && vm.StatusText == "已完成");
        Assert.That(!f.Session.IsDirty && f.Session.Statistics.PassCount == 2);
        vm.StartCommand.Execute(null); vm.Advance(); vm.EndCommand.Execute(null);
        Assert.That(vm.PickedCount == 1 && state.IsIdle && !vm.ResumeCommand.CanExecute(null));
        vm.StartCommand.Execute(null); Assert.That(vm.PickedCount == 0);
        vm.Dispose(); vm.Advance(); Assert.That(state.IsIdle && vm.PickedCount == 0);
    }

    [Case("Picking")]
    public static async Task RealDispatcherTicksCompleteAndInvalidInputBlocksStart()
    {
        using var f = new Fixture(); await f.Load("X:1\nY:1\n$\n");
        using var vm = new PickingSimulationViewModel(f.Session, new(), new TestPresenter(), new Dialogs(), () => true);
        vm.IntervalText = "19"; Assert.That(!vm.StartCommand.CanExecute(null) && vm.ValidationText.Length > 0);
        vm.IntervalText = "20";
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.StatusText) && vm.StatusText == "已完成") completed.TrySetResult(); };
        vm.StartCommand.Execute(null);
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.That(vm.PickedCount == 1);
    }

    [Case("Picking")]
    public static async Task SnakePathsCoverBothAxesAndAllCorners()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:2\n$ $ $\n$ $ $\n");
        var expected = new[] {
            new[] { 0,1,2,5,4,3 }, new[] { 2,1,0,3,4,5 },
            new[] { 3,4,5,2,1,0 }, new[] { 5,4,3,0,1,2 },
            new[] { 0,3,4,1,2,5 }, new[] { 2,5,4,1,0,3 },
            new[] { 3,0,1,4,5,2 }, new[] { 5,2,1,4,3,0 } };
        var index = 0;
        foreach (var axis in Enum.GetValues<PickingAxis>())
        foreach (var corner in Enum.GetValues<PickingCorner>())
        {
            var path = PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, new[] { "$" }, axis, corner);
            Assert.That(path.SequenceEqual(expected[index++]), $"{axis}/{corner}");
            Assert.That(path.Distinct().Count() == 6);
        }
    }

    [Case("Picking")]
    public static async Task EmptyRowsMultipleBinsAndNoDieAreHandled()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:3\n. K $\n. . .\n$ K .\n");
        f.Session.RuleRows.Single(row => row.Symbol == ".").Category = BinCategory.NoDie;
        f.Session.ApplyRuleChanges();
        var path = PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, new[] { "$", "K", "." }, PickingAxis.Rows, PickingCorner.TopLeft);
        Assert.That(path.SequenceEqual(new[] { 1,2,6,7 }), "空行也必须推进蛇形方向");
        Assert.That(PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, Array.Empty<string>(), PickingAxis.Rows, PickingCorner.TopLeft).Count == 0);
    }
}
