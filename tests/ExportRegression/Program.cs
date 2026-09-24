using System.IO;
using System.Windows.Threading;
using Main.Services;
using SkiaSharp;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rendering;
using WaferMap.Rules;
using WaferMap.Services;

internal static class Program
{
    private static int _failures;

    [STAThread]
    private static int Main()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        dispatcher.InvokeAsync(async () =>
        {
            try { await RunTests(); }
            catch (Exception error) { _failures++; Console.WriteLine(error); }
            finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
        });
        Dispatcher.Run();
        Console.WriteLine($"Failures: {_failures}");
        return _failures == 0 ? 0 : 1;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static async Task Test(string name, Func<Task> action)
    {
        try { await action(); Console.WriteLine($"PASS {name}"); }
        catch (Exception error) { _failures++; Console.WriteLine($"FAIL {name}: {error}"); }
    }

    private static async Task RunTests()
    {
        var root = Path.Combine(Path.GetTempPath(), "WaferMapExport-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await Test("Background export yields to dispatcher, rejects duplicates and restores UI state", async () =>
            {
                var operation = new BackgroundExportOperation();
                var uiThread = Environment.CurrentManagedThreadId;
                var states = new List<bool>();
                operation.StateChanged += (_, _) =>
                {
                    Check(Environment.CurrentManagedThreadId == uiThread, "State callback left UI thread");
                    states.Add(operation.IsRunning);
                };
                using var release = new ManualResetEventSlim();
                var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var pending = operation.RunAsync(() =>
                {
                    Check(Environment.CurrentManagedThreadId != uiThread, "Export blocked UI thread");
                    started.SetResult();
                    if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("Worker was not released");
                });
                try
                {
                    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
                    Check(operation.IsRunning && !pending.IsCompleted, "Busy state ended early");
                    var duplicateRan = false;
                    Check(!await operation.RunAsync(() => duplicateRan = true) && !duplicateRan, "Duplicate export ran");
                    var responsive = false;
                    await Dispatcher.CurrentDispatcher.InvokeAsync(() => responsive = true);
                    Check(responsive, "Dispatcher did not process work");
                }
                finally { release.Set(); }
                Check(await pending, "Export not accepted");
                Check(!operation.IsRunning && states.SequenceEqual(new[] { true, false }), "Busy state not restored");
            });

            await Test("Snapshot preserves bins, rules, rotation and visibility after source changes", async () =>
            {
                var cells = new ushort[] { 0, 1 };
                var map = new WaferMapDocument(new("D", "L", "W", "", null, null, 2, 1), new[] { "$", "K" }, cells);
                var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(map.Symbols);
                var render = new WaferMapRenderOptions();
                var snapshot = new MapExportSnapshot(map, rules, new PngExportOptions { Rotation = RotationAngle.Degrees90, RenderOptions = render });
                cells[0] = 1;
                rules.GetRule("$").DisplayName = "Changed";
                render.CategoryVisibility.Pass = false;
                render.InvertX = true;
                var path = Path.Combine(root, "snapshot.csv");
                Check(await new BackgroundExportOperation().RunAsync(() => snapshot.ExportCsv(path)), "Export rejected");
                var csv = File.ReadAllText(path);
                Check(csv.Contains("0,0,0,0,$,Pass,Pass,True,True") && csv.Contains("1,0,0,1,K,Fail,K,True,True"), csv);
                Check(File.ReadAllBytes(path).Take(3).SequenceEqual(new byte[] { 239, 187, 191 }), "Missing CSV BOM");
            });

            await Test("Failed real export resets busy state and permits retry", async () =>
            {
                var operation = new BackgroundExportOperation();
                var map = new TextWaferMapParser().Parse("X:1\nY:1\n$\n");
                var snapshot = new MapExportSnapshot(map, BinRuleSet.CreateDefault().MergeDiscoveredSymbols(map.Symbols), new PngExportOptions());
                var failed = false;
                try { await operation.RunAsync(() => snapshot.ExportCsv(root)); }
                catch (UnauthorizedAccessException) { failed = true; }
                Check(failed && !operation.IsRunning, "Failed export left operation busy");
                var path = Path.Combine(root, "retry.csv");
                Check(await operation.RunAsync(() => snapshot.ExportCsv(path)) && File.Exists(path), "Retry failed");
            });

            foreach (var mode in new[] { PngExportMode.FullMap, PngExportMode.CurrentView })
            {
                await Test($"{mode} PNG renders snapshot on background thread", async () =>
                {
                    var map = new TextWaferMapParser().Parse("X:1\nY:1\n$\n");
                    var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(map.Symbols);
                    rules.GetRule("$").ColorHex = "#FF0000";
                    var render = new WaferMapRenderOptions { ShowCoordinates = false, ShowGrid = false, ShowFlat = false, CellGap = 0 };
                    var snapshot = new MapExportSnapshot(map, rules, new PngExportOptions
                    {
                        Mode = mode, Scale = 1, LogicalViewportWidth = 40, LogicalViewportHeight = 40,
                        ViewportZoom = 20, ViewportCenterX = 0.5, ViewportCenterY = 0.5, RenderOptions = render
                    });
                    rules.GetRule("$").ColorHex = "#0000FF";
                    render.CategoryVisibility.Pass = false;
                    var path = Path.Combine(root, mode + ".png");
                    await new BackgroundExportOperation().RunAsync(() => snapshot.ExportPng(path));
                    using var bitmap = SKBitmap.Decode(path);
                    Check(bitmap is not null, "Invalid PNG");
                    Check(bitmap!.Width == (mode == PngExportMode.FullMap ? 36 : 40), "Wrong PNG width");
                    Check(bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2) == SKColors.Red, "Snapshot color/visibility changed");
                });
            }
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
