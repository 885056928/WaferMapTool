using Main.ViewModels;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Services;

namespace MvvmRegression;

internal static class PickingTraversalTests
{
    [Case("PickingTraversal")]
    public static async Task NarrowerNextRowDefersTailAndPicksItInReverse()
    {
        using var f = new Fixture();
        await f.Load("X:5\nY:2\n$ $ $ $ $\n$ $ $ . .\n");
        var map = new TestPresenter();
        using var vm = new PickingSimulationViewModel(f.Session, new(), map, new Dialogs(), () => true);
        vm.IntervalText = "10000";
        vm.StartCommand.Execute(null);
        Assert.That(map.PickingPath.SequenceEqual(new[] { 0, 1, 4, 3, 2, 7, 6, 5 }),
            "应从与 B 对齐的 C 点空走到 A，再反向挑完行尾后衔接 B");
        vm.Advance(); vm.Advance();
        Assert.That(vm.PickedCount == 2 && map.PickingCurrent == 2);
        vm.Advance();
        Assert.That(vm.PickedCount == 2 && map.PickingCurrent == 3 && map.Centered == 3,
            "空走不能增加已挑数量，自动居中应跟随移动位置");
        vm.PauseCommand.Execute(null); vm.Advance();
        Assert.That(vm.PickedCount == 2 && map.PickingCurrent == 3);
        vm.ResumeCommand.Execute(null); vm.Advance();
        Assert.That(vm.PickedCount == 2 && map.PickingCurrent == 4);
        vm.Advance();
        Assert.That(vm.PickedCount == 3 && map.PickingCurrent == 3);
        vm.Advance(); vm.Advance();
        Assert.That(vm.PickedCount == 5 && map.PickingCurrent == 7);
        vm.Advance(); vm.Advance(); vm.Advance();
        Assert.That(vm.PickedCount == 8 && vm.StatusText == "已完成" && !f.Session.IsDirty);
        vm.ResetCommand.Execute(null);
        Assert.That(vm.PickedCount == 0 && map.PickingPath.Count == 0 && map.PickingCurrent is null);
    }

    [Case("PickingTraversal")]
    public static async Task WiderNextRowUsesChipPathWithoutPickingTransitCells()
    {
        using var f = new Fixture();
        await f.Load("X:5\nY:2\n$ $ $ . .\n$ $ $ $ $\n");
        var map = new TestPresenter();
        using var vm = new PickingSimulationViewModel(f.Session, new(), map, new Dialogs(), () => true);
        vm.IntervalText = "20"; vm.StartCommand.Execute(null);
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(60));
        Assert.That(vm.PickedCount == 3 && map.PickingCurrent == 7,
            "跨行不可直接跳到远端，应先沿芯片移动到下一行");
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(80));
        Assert.That(vm.PickedCount == 3 && map.PickingCurrent == 8);
        vm.AutoCenter = false;
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(100));
        Assert.That(vm.PickedCount == 3 && map.PickingCurrent == 9 && map.Centered == 8);
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(120));
        Assert.That(vm.PickedCount == 4 && map.PickingCurrent == 8);
        vm.AdvanceElapsed(TimeSpan.FromMilliseconds(200));
        Assert.That(vm.StatusText == "已完成" && vm.PickedCount == 8);
    }

    [Case("PickingTraversal")]
    public static async Task EmptyAlignedPositionMovesForwardToNextChipBeforeReturning()
    {
        using var f = new Fixture();
        await f.Load("X:5\nY:2\n$ $ . $ $\n$ $ $ K .\n");
        var map = new TestPresenter();
        using var vm = new PickingSimulationViewModel(f.Session, new(), map, new Dialogs(), () => true);
        vm.IntervalText = "10000"; vm.StartCommand.Execute(null);
        Assert.That(map.PickingPath.SequenceEqual(new[] { 0, 1, 4, 3, 7, 6, 5 }),
            "对齐位置为空时，从前方下一颗实体芯片开始空走，再反向挑料");
        var visited = new List<int>();
        while (vm.IsActive)
        {
            Assert.That(map.PickingCurrent is { } index && index != 2 && index != 9,
                "移动不可经过无芯片的位置");
            visited.Add(map.PickingCurrent!.Value);
            vm.Advance();
        }
        Assert.That(visited.IndexOf(3) < visited.IndexOf(4));
        Assert.That(vm.PickedCount == 7 && !map.PickingPath.Contains(8), "未勾选 Bin 可通行但不可挑料");
    }

    [Case("PickingTraversal")]
    public static async Task DisconnectedChipsStopInsteadOfJumpingAcrossEmptyArea()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ . $\n");
        var map = new TestPresenter(); var dialogs = new Dialogs();
        using var vm = new PickingSimulationViewModel(f.Session, new(), map, dialogs, () => true);
        vm.StartCommand.Execute(null);
        Assert.That(!vm.IsActive && vm.PickedCount == 0 && dialogs.Errors.Count == 1,
            "不存在实体芯片连通路径时，应提示并拒绝直接跳转");
    }

    [Case("PickingTraversal")]
    public static async Task ManualFirstRemainsFirstPickAndPriorChipsAreOnlyTransit()
    {
        using var f = new Fixture(); await f.Load("X:5\nY:2\n$ $ $ $ $\n$ $ $ . .\n");
        var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(2); vm.Picking.SetFirstCellCommand.Execute(null);
        vm.Picking.IntervalText = "10000"; vm.Picking.StartCommand.Execute(null);
        Assert.That(map.PickingPath.SequenceEqual(new[] { 2, 4, 3, 7, 6, 5 }),
            "自定义首颗仍须第一颗挑料，前面的芯片不可在绕行时补挑");
        vm.Picking.Advance();
        Assert.That(vm.Picking.PickedCount == 1 && map.PickingCurrent == 3);
        vm.Picking.Advance();
        Assert.That(vm.Picking.PickedCount == 1 && map.PickingCurrent == 4);
        vm.Picking.EndCommand.Execute(null);
        f.Session.ApplyRuleChanges();
        Assert.That(vm.Picking.PickedCount == 1 && vm.Picking.StatusText == "已结束",
            "未变化的规则提交不能因实际挑料顺序不同于基础扫描顺序而清除进度");
        vm.Picking.ResetCommand.Execute(null);
        Assert.That(vm.Picking.TotalCount == 6 && !map.PickingPath.Any());
    }

    [Case("PickingTraversal")]
    public static async Task BothAxesAllCornersAndTransformsKeepEveryPickAndSafeMovement()
    {
        using var f = new Fixture();
        await f.Load("X:5\nY:4\n$ $ $ $ $\n$ K $ . .\n$ $ $ $ .\n$ $ $ $ $\n");
        var document = f.Session.CurrentDocument!;
        var rules = f.Session.CurrentRules;
        foreach (var rotation in Enum.GetValues<RotationAngle>())
        foreach (var invertX in new[] { false, true })
        foreach (var invertY in new[] { false, true })
        foreach (var axis in Enum.GetValues<PickingAxis>())
        foreach (var corner in Enum.GetValues<PickingCorner>())
        {
            var path = PickingPathService.Build(document, rules, new[] { "$" }, axis, corner, rotation, invertX, invertY);
            var steps = PickingPathService.BuildSteps(document, rules, path, axis, corner, rotation, invertX, invertY);
            var picked = steps.Where(step => step.IsPick).Select(step => step.CellIndex).ToArray();
            Assert.That(picked[0] == path[0] && picked.Order().SequenceEqual(path.Order()),
                $"必须保留首颗、不漏挑、不重复挑：{axis}/{corner}/{rotation}/{invertX}/{invertY}");
            AssertSafeMovement(document, steps);
        }
        await f.Load("X:2\nY:5\n$ $\n$ $\n$ $\n$ .\n$ .\n");
        var columnPath = PickingPathService.Build(f.Session.CurrentDocument!, f.Session.CurrentRules, new[] { "$" },
            PickingAxis.Columns, PickingCorner.TopLeft);
        var columnSteps = PickingPathService.BuildSteps(f.Session.CurrentDocument!, f.Session.CurrentRules, columnPath,
            PickingAxis.Columns, PickingCorner.TopLeft, RotationAngle.Degrees0, false, false);
        Assert.That(columnSteps.Where(step => step.IsPick).Select(step => step.CellIndex)
            .SequenceEqual(new[] { 0, 2, 8, 6, 4, 5, 3, 1 }), "按列扫描同样需要先空走到尾端再反向挑料");
    }

    [Case("PickingTraversal")]
    public static async Task EmptyAlignedPositionIsInterpretedInDisplayCoordinates()
    {
        using var f = new Fixture();
        await f.Load("X:5\nY:2\n$ $ . $ $\n$ $ $ K .\n");
        var original = f.Session.CurrentDocument!;
        // 将同一显示形状存成不同原始坐标，期望始终在显示 X=3 处空走到尾端再反挑。
        foreach (var rotation in Enum.GetValues<RotationAngle>())
        foreach (var invertX in new[] { false, true })
        foreach (var invertY in new[] { false, true })
        {
            var width = rotation is RotationAngle.Degrees90 or RotationAngle.Degrees270 ? 2 : 5;
            var height = 10 / width;
            var ids = new ushort[10];
            for (var y = 0; y < 2; y++)
            for (var x = 0; x < 5; x++)
            {
                var cell = RotationMath.ToOriginal(x, y, width, height, rotation, invertX, invertY);
                ids[cell.Y * width + cell.X] = original.GetSymbolId(x, y);
            }
            var document = new WaferMapDocument(original.Metadata with { Columns = width, Rows = height }, original.Symbols, ids);
            var path = PickingPathService.Build(document, f.Session.CurrentRules, new[] { "$" }, PickingAxis.Rows,
                PickingCorner.TopLeft, rotation, invertX, invertY);
            var steps = PickingPathService.BuildSteps(document, f.Session.CurrentRules, path, PickingAxis.Rows,
                PickingCorner.TopLeft, rotation, invertX, invertY);
            var pickedDisplay = steps.Where(step => step.IsPick).Select(step => RotationMath.ToDisplay(
                step.CellIndex % width, step.CellIndex / width, width, height, rotation, invertX, invertY))
                .Select(cell => cell.Y * 5 + cell.X);
            Assert.That(pickedDisplay.SequenceEqual(new[] { 0, 1, 4, 3, 7, 6, 5 }));
            AssertSafeMovement(document, steps);
        }
    }

    [Case("PickingTraversal")]
    public static async Task StraightTransitDoesNotAllocateWholeMapSearchForEverySkippedBin()
    {
        using var f = new Fixture();
        var row = string.Join(" ", Enumerable.Range(0, 100).Select(x => x % 2 == 0 ? "$" : "K"));
        await f.Load("X:100\nY:100\n" + string.Join("\n", Enumerable.Repeat(row, 100)) + "\n");
        var document = f.Session.CurrentDocument!;
        var path = PickingPathService.Build(document, f.Session.CurrentRules, new[] { "$" }, PickingAxis.Rows, PickingCorner.TopLeft);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var steps = PickingPathService.BuildSteps(document, f.Session.CurrentRules, path, PickingAxis.Rows,
            PickingCorner.TopLeft, RotationAngle.Degrees0, false, false);
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.That(steps.Count(step => step.IsPick) == 5000 && steps.Count == 9900);
        Assert.That(allocated < 8 * 1024 * 1024,
            $"实体直线通行不应逐次分配整图搜索数组，本例累计分配 {allocated:N0} 字节");
        AssertSafeMovement(document, steps);
    }

    private static void AssertSafeMovement(WaferMapDocument document, IReadOnlyList<PickingStep> steps)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var current = steps[i].CellIndex;
            Assert.That(document.Symbols[document.CellSymbolIds.Span[current]] != ".");
            if (i == 0) continue;
            var previous = steps[i - 1].CellIndex;
            var dx = Math.Abs(current % document.Width - previous % document.Width);
            var dy = Math.Abs(current / document.Width - previous / document.Width);
            Assert.That(dx <= 1 && dy <= 1, "每次只能沿芯片走一步，不能跨空区跳转");
            if (dx == 0 || dy == 0) continue;
            Assert.That(document.GetSymbol(current % document.Width, previous / document.Width) != "."
                && document.GetSymbol(previous % document.Width, current / document.Width) != ".",
                "斜向不可穿过障碍夹角");
        }
    }
}
