global using System.IO;
using WaferMap.ViewModels;
namespace MvvmRegression;
[AttributeUsage(AttributeTargets.Method)]
internal sealed class CaseAttribute(string group) : Attribute { public string Group { get; } = group; }
internal static class Assert
{
    public static void That(bool condition, string message = "Assertion failed")
    { if (!condition) throw new Exception(message); }
    public static async Task Throws<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}");
    }
}
internal sealed class Fixture : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "WaferMvvm-" + Guid.NewGuid().ToString("N"));
    public WaferMapSession Session { get; }
    public Fixture() { Directory.CreateDirectory(Root); Session = new WaferMapSession(Path.Combine(Root, "settings.json")); }
    public string File(string name) => Path.Combine(Root, name);
    public async Task Load(string text = "X:2\nY:1\n$ K\n")
    {
        var path = File("input.txt");
        System.IO.File.WriteAllText(path, text);
        await Session.LoadFileAsync(path);
    }
    public void Dispose()
    {
        var target = Path.GetFullPath(Root);
        if (!target.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(target).StartsWith("WaferMvvm-")) throw new InvalidOperationException("Unsafe fixture path");
        Directory.Delete(target, true);
    }
}
