using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Parsing;

var failures = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
void Test(string name, Action action)
{
    try { action(); Console.WriteLine($"PASS {name}"); }
    catch (Exception error) { failures++; Console.WriteLine($"FAIL {name}: {error.GetType().Name}: {error.Message}"); }
}
void ParseError(Action action, string messageFragment, int? line = null)
{
    try { action(); }
    catch (WaferMapParseException error)
    {
        Check(error.Message.Contains(messageFragment, StringComparison.OrdinalIgnoreCase), error.Message);
        if (line is not null) Check(error.LineNumber == line, $"Expected line {line}, got {error.LineNumber}");
        return;
    }
    throw new Exception("Expected WaferMapParseException");
}

var root = Path.Combine(Path.GetTempPath(), "WaferMapBoundary-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    Test("Missing settings use defaults without warning", () =>
    {
        var store = new WaferMapSettingsStore(Path.Combine(root, "missing.json"));
        Check(store.Load().Profiles.Count == 1 && store.LastLoadWarning is null, "Missing settings fallback failed");
    });
    Test("Corrupt settings are backed up without altering source", () =>
    {
        var path = Path.Combine(root, "corrupt.json");
        File.WriteAllText(path, "{broken");
        var store = new WaferMapSettingsStore(path);
        Check(store.Load().Profiles.Count == 1, "No default profile");
        Check(store.LastLoadBackupPath is not null && File.ReadAllText(store.LastLoadBackupPath) == "{broken", "Backup not preserved");
        Check(File.ReadAllText(path) == "{broken", "Source changed");
        var firstBackup = store.LastLoadBackupPath;
        store.Load();
        Check(firstBackup != store.LastLoadBackupPath && File.Exists(firstBackup), "Repeated recovery overwrote backup");
    });
    Test("Locked settings recover even when backup cannot read source", () =>
    {
        var path = Path.Combine(root, "locked.json");
        File.WriteAllText(path, "{broken");
        var store = new WaferMapSettingsStore(path);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Check(store.Load().Profiles.Count == 1, "No default profile");
            Check(store.LastLoadBackupPath is null, "Claimed a successful backup");
            Check(!string.IsNullOrWhiteSpace(store.LastLoadWarning), "Missing warning");
        }
        store.Save(WaferMapSettings.CreateDefault());
        store.Load();
        Check(store.LastLoadWarning is null && store.LastLoadBackupPath is null, "Stale warning after recovery");
    });
    Test("RowData accepts spaces and case around header delimiters", () =>
    {
        var map = new TextWaferMapParser().Parse("rowct : 1\ncolct\t: 2\nrowdata : 001 ___\n");
        Check(map.Format == WaferMapFormat.RowData && map.GetSymbol(1, 0) == "___", "Wrong parsed map");
    });
    foreach (var rowData in new[] { false, true })
    {
        var prefix = rowData ? "RowData" : "Classic";
        string Input(int x, int y, string cells) => rowData
            ? $"COLCT:{x}\nROWCT:{y}\nRowData:{cells}\n"
            : $"X:{x}\nY:{y}\n{cells}\n";
        Test($"{prefix} rejects oversized dimensions before reading rows", () =>
            ParseError(() => new TextWaferMapParser().Parse(Input(int.MaxValue, 2, "001")), "limit", 2));
        Test($"{prefix} rejects cell budget excess without integer overflow", () =>
            ParseError(() => new TextWaferMapParser().Parse(Input(2000, 2001, "001")), "limit", 2));
        Test($"{prefix} accepts dimensions at the cell budget before row validation", () =>
            ParseError(() => new TextWaferMapParser().Parse(Input(2000, 2000, "001")), "cells", 3));
        Test($"{prefix} rejects zero dimensions", () =>
            ParseError(() => new TextWaferMapParser().Parse(Input(0, 1, "001")), "positive", 1));
        Test($"{prefix} rejects excess symbols with a parse error", () =>
            ParseError(() => new TextWaferMapParser().Parse(Input(65537, 1, string.Join(' ', Enumerable.Range(0, 65537)))), "symbol", 3));
        Test($"{prefix} accepts full ushort symbol range", () =>
        {
            var map = new TextWaferMapParser().Parse(Input(65536, 1, string.Join(' ', Enumerable.Range(0, 65536))));
            Check(map.GetSymbol(65535, 0) == "65535", "Last symbol lost");
        });
        Test($"{prefix} rejects incorrect column count", () =>
            ParseError(() => new TextWaferMapParser().Parse(Input(2, 1, "001")), "cells", 3));
    }
    Test("Empty RowData row cannot become an empty bin symbol", () =>
        ParseError(() => new RowDataWaferMapParser().Parse("COLCT:1\nROWCT:1\nRowData:   \n"), "cells", 3));
    Test("Both parser entry points reject oversized text", () =>
    {
        var text = new string(' ', 64 * 1024 * 1024 + 1);
        ParseError(() => new TextWaferMapParser().Parse(text), "limit");
        ParseError(() => new RowDataWaferMapParser().Parse(text), "limit");
    });
    foreach (var sample in args)
    {
        Test($"Sample {Path.GetFileName(sample)}", () =>
        {
            var map = new TextWaferMapParser().Parse(File.ReadAllText(sample));
            Check(map.CellCount > 0 && map.CellSymbolIds.Length == map.CellCount, "Invalid sample dimensions");
        });
    }
}
finally
{
    // Delete only this run's uniquely named temporary fixture directory.
    Directory.Delete(root, recursive: true);
}
Console.WriteLine($"Failures: {failures}");
return failures == 0 ? 0 : 1;
