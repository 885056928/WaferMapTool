using Main.ViewModels;
using SkiaSharp;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rendering;
using WaferMap.Rules;
using WaferMap.Services;

namespace MvvmRegression;

internal static class PathSimulationTests
{
    [Case("Path")]
    public static async Task RulesInvalidateRouteWithoutLosingEndpointMarkersAndTransformsKeepCoordinates()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ K $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(0); vm.PathSimulation.SetACommand.Execute(null); map.Select(2); vm.PathSimulation.SetBCommand.Execute(null);
        await vm.PathSimulation.PlanCommand.ExecuteAsync(); Assert.That(vm.PathSimulation.TotalSteps == 2);
        f.Session.RuleRows.Single(row => row.Symbol == "K").Category = BinCategory.NoDie; f.Session.ApplyRuleChanges();
        Assert.That(vm.PathSimulation.AIndex == 0 && vm.PathSimulation.BIndex == 2 && map.MovementA == 0 && map.MovementB == 2 && map.MovementPath.Count == 0);
        vm.Configuration.InvertX = true;
        Assert.That(vm.PathSimulation.AText.Contains("显示 X: 2") && vm.PathSimulation.AIndex == 0);
        await vm.PathSimulation.PlanCommand.ExecuteAsync(); Assert.That(vm.PathSimulation.ValidationText.Contains("无可达路径"));
    }
    [Case("Path")]
    public static void AStarMatchesReferenceShortestCostOnVariedObstacles()
    {
        var random = new Random(1729);
        for (var sample = 0; sample < 40; sample++)
        {
            var cells = Enumerable.Range(0, 25).Select(_ => random.Next(100) < 30 ? "." : "$").ToArray();
            cells[0] = cells[24] = "$";
            var doc = new TextWaferMapParser().Parse("X:5\nY:5\n" + string.Join("\n", Enumerable.Range(0, 5)
                .Select(y => string.Join(" ", cells.Skip(y * 5).Take(5)))) + "\n");
            var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(doc.Symbols);
            var path = AStarPathService.Find(doc, rules, 0, 24);
            // 独立的无启发式最短距离参考，验证 A* 不因斜向估价或障碍绕行丢失最优路径。
            var distances = Enumerable.Repeat(int.MaxValue, 25).ToArray(); var visited = new bool[25]; distances[0] = 0;
            for (var iteration = 0; iteration < 25; iteration++)
            {
                var current = Enumerable.Range(0, 25).Where(i => !visited[i]).OrderBy(i => distances[i]).First();
                if (distances[current] == int.MaxValue) break;
                visited[current] = true;
                foreach (var next in Enumerable.Range(0, 25).Where(i => cells[i] == "$" && i != current))
                {
                    var dx = Math.Abs(next % 5 - current % 5); var dy = Math.Abs(next / 5 - current / 5);
                    if (dx > 1 || dy > 1) continue;
                    if (dx == 1 && dy == 1 && (cells[current / 5 * 5 + next % 5] == "." || cells[next / 5 * 5 + current % 5] == ".")) continue;
                    distances[next] = Math.Min(distances[next], distances[current] + (dx == 1 && dy == 1 ? 14 : 10));
                }
            }
            if (distances[24] == int.MaxValue) { Assert.That(path.Count == 0); continue; }
            Assert.That(path[0] == 0 && path[^1] == 24 && path.Distinct().Count() == path.Count);
            var cost = 0;
            for (var i = 1; i < path.Count; i++)
            {
                var from = path[i - 1]; var to = path[i];
                var dx = Math.Abs(to % 5 - from % 5); var dy = Math.Abs(to / 5 - from / 5);
                Assert.That(dx <= 1 && dy <= 1 && cells[to] == "$" && dx + dy > 0);
                if (dx == 1 && dy == 1) Assert.That(cells[from / 5 * 5 + to % 5] == "$" && cells[to / 5 * 5 + from % 5] == "$");
                cost += dx == 1 && dy == 1 ? 14 : 10;
            }
            Assert.That(cost == distances[24], $"地图 {sample} 未得到最短路径");
        }
    }

    [Case("Path")]
    public static void MovementOverlayFollowsRotationMirrorsAndDoesNotAffectPlainRendering()
    {
        var doc = new TextWaferMapParser().Parse("X:3\nY:1\n$ $ $\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(doc.Symbols);
        var path = new[] { 0,1,2 }; var order = new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2 };
        var renderer = new WaferMapRenderer(); var options = new WaferMapRenderOptions { ShowGrid = false, ShowCoordinates = false, ShowFlat = false };
        foreach (var rotation in Enum.GetValues<RotationAngle>())
        foreach (var invertX in new[] { false, true })
        foreach (var invertY in new[] { false, true })
        {
            var size = RotationMath.GetDisplaySize(3, 1, rotation);
            var viewport = new ViewportState { Rotation = rotation, InvertX = invertX, InvertY = invertY, Zoom = 50, CenterX = size.X / 2d, CenterY = size.Y / 2d };
            var a = RotationMath.ToDisplay(0, 0, 3, 1, rotation, invertX, invertY);
            var b = RotationMath.ToDisplay(1, 0, 3, 1, rotation, invertX, invertY);
            var middle = viewport.DisplayToScreen((a.X + b.X) / 2d + .5, (a.Y + b.Y) / 2d + .5, 320, 240);
            using var bitmap = new SKBitmap(320, 240); using var canvas = new SKCanvas(bitmap);
            var empty = new HashSet<int>();
            renderer.Draw(canvas, doc, rules, viewport, options, empty, empty, -1, 320, 240);
            var plain = bitmap.GetPixel((int)middle.X, (int)middle.Y);
            renderer.Draw(canvas, doc, rules, viewport, options, empty, empty, -1, 320, 240,
                movementPath: path, movementOrder: order, movementStep: 0, movementA: 0, movementB: 2);
            Assert.That(bitmap.GetPixel((int)middle.X, (int)middle.Y) == new SKColor(0xD8, 0xA2, 0x3A), $"计划路径 {rotation}/{invertX}/{invertY}");
            renderer.Draw(canvas, doc, rules, viewport, options, empty, empty, -1, 320, 240,
                movementPath: path, movementOrder: order, movementStep: 1, movementA: 0, movementB: 2);
            Assert.That(bitmap.GetPixel((int)middle.X, (int)middle.Y) == new SKColor(0x6C, 0xB7, 0xD6));
            renderer.Draw(canvas, doc, rules, viewport, options, empty, empty, -1, 320, 240);
            Assert.That(bitmap.GetPixel((int)middle.X, (int)middle.Y) == plain);
        }
    }

    [Case("Path")]
    public static async Task PlanningCancellationFailuresAndDisposalReleaseBusyState()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ $ $\n"); var map = new TestPresenter(); var dialogs = new Dialogs();
        using var vm = new MainWindowViewModel(f.Session, dialogs, new Edits(), map, new());
        map.Select(0); vm.PathSimulation.SetACommand.Execute(null); map.Select(2); vm.PathSimulation.SetBCommand.Execute(null);
        System.ComponentModel.PropertyChangedEventHandler cancelPlanning = (_, e) =>
        {
            if (e.PropertyName == nameof(vm.PathSimulation.StatusText) && vm.PathSimulation.StatusText == "正在规划") vm.PathSimulation.EndCommand.Execute(null);
        };
        vm.PathSimulation.PropertyChanged += cancelPlanning; await vm.PathSimulation.StartCommand.ExecuteAsync();
        vm.PathSimulation.PropertyChanged -= cancelPlanning;
        Assert.That(!vm.PathSimulation.IsActive && vm.PathSimulation.StatusText == "已结束" && vm.OpenCommand.CanExecute(null) && dialogs.Errors.Count == 0);
        map.FailMovement = true; await vm.PathSimulation.StartCommand.ExecuteAsync();
        Assert.That(!vm.PathSimulation.IsActive && vm.OpenCommand.CanExecute(null) && dialogs.Errors.Count == 1);
        map.FailMovement = false; vm.PathSimulation.IntervalText = "10000"; await vm.PathSimulation.StartCommand.ExecuteAsync();
        vm.Dispose(); vm.PathSimulation.Advance();
        Assert.That(!vm.PathSimulation.IsActive && vm.PathSimulation.CompletedSteps == 0);
    }
    [Case("Path")]
    public static async Task EightDirectionsUseDiagonalShortestPathAndAvoidBlockedCorners()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:3\n$ $ $\n$ K $\n$ $ $\n");
        var path = AStarPathService.Find(f.Session.CurrentDocument!, f.Session.CurrentRules, 0, 8);
        Assert.That(path.SequenceEqual(new[] { 0,4,8 }));
        await f.Load("X:2\nY:2\n$ .\n. $\n");
        Assert.That(AStarPathService.Find(f.Session.CurrentDocument!, f.Session.CurrentRules, 0, 3).Count == 0,
            "斜走不能从两个空芯片的夹角穿过");
        await f.Load("X:2\nY:2\n$ .\n$ $\n");
        Assert.That(AStarPathService.Find(f.Session.CurrentDocument!, f.Session.CurrentRules, 0, 3).SequenceEqual(new[] { 0,2,3 }));
    }

    [Case("Path")]
    public static async Task ObstaclesDetoursSamePointBoundariesAndCancellation()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:3\n$ . $\n$ . $\n$ $ $\n");
        var doc = f.Session.CurrentDocument!;
        var path = AStarPathService.Find(doc, f.Session.CurrentRules, 0, 2);
        Assert.That(path.SequenceEqual(new[] { 0,3,6,7,8,5,2 }));
        Assert.That(AStarPathService.Find(doc, f.Session.CurrentRules, 0, 0).SequenceEqual(new[] { 0 }));
        Assert.That(AStarPathService.Find(doc, f.Session.CurrentRules, 1, 2).Count == 0);
        await Assert.Throws<ArgumentOutOfRangeException>(() => Task.FromResult(AStarPathService.Find(doc, f.Session.CurrentRules, -1, 2)));
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.Throws<OperationCanceledException>(() => Task.FromResult(AStarPathService.Find(doc, f.Session.CurrentRules, 0, 2, cancel.Token)));
    }

    [Case("Path")]
    public static async Task MovementCountsEdgesAndSupportsPauseResetCenteringAndLocks()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:3\n$ $ $\n$ $ $\n$ $ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        Assert.That(vm.PathSimulation.AutoCenter && !vm.PathSimulation.StartCommand.CanExecute(null));
        map.Select(0); vm.PathSimulation.SetACommand.Execute(null);
        map.Select(8); vm.PathSimulation.SetBCommand.Execute(null);
        vm.PathSimulation.IntervalText = "10000"; await vm.PathSimulation.StartCommand.ExecuteAsync();
        Assert.That(vm.PathSimulation.TotalSteps == 2 && vm.PathSimulation.CompletedSteps == 0 && map.Centered == 0);
        Assert.That(map.MovementPath.SequenceEqual(new[] { 0,4,8 }) && !vm.Picking.StartCommand.CanExecute(null));
        Assert.That(!vm.OpenCommand.CanExecute(null) && !vm.RotateCommand.CanExecute(null) && !vm.PathSimulation.SetACommand.CanExecute(null));
        Assert.That(!await vm.RequestCloseAsync());
        map.Select(2); Assert.That(f.Session.SelectedIndices.SequenceEqual(new[] { 8 }) && map.Selected.SequenceEqual(new[] { 8 }));
        vm.PathSimulation.Advance(); Assert.That(map.Centered == 4 && map.MovementStep == 1);
        vm.PathSimulation.PauseCommand.Execute(null); vm.PathSimulation.Advance(); Assert.That(vm.PathSimulation.CompletedSteps == 1);
        vm.PathSimulation.AutoCenter = false; vm.PathSimulation.ResumeCommand.Execute(null); vm.PathSimulation.Advance();
        Assert.That(vm.PathSimulation.StatusText == "已完成" && map.Centered == 4 && map.MovementStep == 2);
        vm.PathSimulation.ResetCommand.Execute(null);
        Assert.That(vm.PathSimulation.CompletedSteps == 0 && vm.PathSimulation.TotalSteps == 2 && map.MovementStep == 0);
        Assert.That(!f.Session.IsDirty && vm.PathSimulation.AIndex == 0 && vm.PathSimulation.BIndex == 8);
        await vm.PathSimulation.StartCommand.ExecuteAsync(); vm.PathSimulation.EndCommand.Execute(null);
        Assert.That(vm.PathSimulation.StatusText == "已结束" && !vm.PathSimulation.ResumeCommand.CanExecute(null));
    }

    [Case("Path")]
    public static async Task InvalidSelectionUnreachableAndNewMapClearEndpoints()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:1\n$ . $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(0,2); Assert.That(!vm.PathSimulation.SetACommand.CanExecute(null));
        map.Select(1); Assert.That(!vm.PathSimulation.SetACommand.CanExecute(null));
        map.Select(0); vm.PathSimulation.SetACommand.Execute(null); map.Select(2); vm.PathSimulation.SetBCommand.Execute(null);
        await vm.PathSimulation.PlanCommand.ExecuteAsync();
        Assert.That(vm.PathSimulation.ValidationText.Contains("无可达路径") && !vm.PathSimulation.IsActive && map.MovementPath.Count == 0);
        vm.PathSimulation.IntervalText = "19"; Assert.That(!vm.PathSimulation.StartCommand.CanExecute(null));
        await f.Load(); Assert.That(vm.PathSimulation.AIndex is null && vm.PathSimulation.BIndex is null);
    }

    [Case("Path")]
    public static async Task SamePointCompletesImmediatelyAndDelayedTicksKeepStepRate()
    {
        using var f = new Fixture(); await f.Load("X:3\nY:3\n$ $ $\n$ $ $\n$ $ $\n"); var map = new TestPresenter();
        using var vm = new MainWindowViewModel(f.Session, new Dialogs(), new Edits(), map, new());
        map.Select(0); vm.PathSimulation.SetACommand.Execute(null); vm.PathSimulation.SetBCommand.Execute(null);
        await vm.PathSimulation.StartCommand.ExecuteAsync();
        Assert.That(vm.PathSimulation.TotalSteps == 0 && vm.PathSimulation.StatusText == "已完成" && !vm.PathSimulation.IsActive);
        map.Select(8); vm.PathSimulation.SetBCommand.Execute(null); vm.PathSimulation.IntervalText = "20";
        await vm.PathSimulation.StartCommand.ExecuteAsync(); vm.PathSimulation.AdvanceElapsed(TimeSpan.FromMilliseconds(40));
        Assert.That(vm.PathSimulation.CompletedSteps == 2 && vm.PathSimulation.StatusText == "已完成");
    }
}
