using System.Reflection;
using System.Windows;
using System.Windows.Threading;
namespace MvvmRegression;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("/Main;component/Themes/IndustrialTheme.xaml", UriKind.Relative) });
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var failures = 0;
        var count = 0;
        var group = args.Length == 2 && args[0] == "--group" ? args[1] : null;
        application.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                if (args.Length == 2 && args[0] == "--smoke")
                {
                    count++;
                    await WindowIntegrationTests.SampleStartupAndClose(args[1]);
                    Console.WriteLine($"PASS Window/SampleStartupAndClose {Path.GetFileName(args[1])}");
                    return;
                }
                foreach (var type in Assembly.GetExecutingAssembly().GetTypes().OrderBy(t => t.Name))
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    var attribute = method.GetCustomAttribute<CaseAttribute>();
                    if (attribute is null || group is not null && attribute.Group != group) continue;
                    count++;
                    try
                    {
                        if (method.Invoke(null, null) is Task pending) await pending.WaitAsync(TimeSpan.FromSeconds(20));
                        Console.WriteLine($"PASS {attribute.Group}/{method.Name}");
                    }
                    catch (Exception error)
                    {
                        failures++;
                        Console.WriteLine($"FAIL {attribute.Group}/{method.Name}: {error.InnerException ?? error}");
                    }
                }
                if (count == 0) { failures++; Console.WriteLine("FAIL No tests selected"); }
            }
            catch (Exception error) { failures++; Console.WriteLine($"FAIL {error}"); }
            finally { application.Shutdown(); }
        });
        application.Run();
        Console.WriteLine($"Tests: {count}; Failures: {failures}");
        return failures == 0 ? 0 : 1;
    }
}
