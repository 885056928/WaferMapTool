using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Parsing;

var failures = 0;
WaferMapDocument Strict(string text) => new TextWaferMapParser().Parse(text, new TextImportOptions { DimensionPolicy = TextDimensionPolicy.StrictHeader }, Array.Empty<BinRule>()).Document;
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
    TextImportResult Custom(string text, TextCellFormat format = TextCellFormat.Characters, string? empty = null)
        => new TextWaferMapParser().Parse(text, new TextImportOptions { Mode = TextImportMode.Custom, CellFormat = format, RowPrefixes = new() { "DataRow:" }, EmptyFieldSymbol = empty }, new[] { new BinRule { Symbol = ".", Category = BinCategory.NoDie }, new BinRule { Symbol = "1", Category = BinCategory.Pass }, new BinRule { Symbol = "$" }, new BinRule { Symbol = "X" }, new BinRule { Symbol = "001" }, new BinRule { Symbol = "___" }, new BinRule { Symbol = "$$$" }, new BinRule { Symbol = "F2" }, new BinRule { Symbol = "A\"B" } });
    Test("AutomaticDetectionIgnoresFilename", () =>
    {
        var d = new TextWaferMapParser().Parse("//Row Count:2\n//Column Count:3\n\n012\n345");
        Check(d.Width == 3 && d.Height == 2 && d.GetSymbol(2, 1) == "5", "Numeric header became cells");
    });
    Test("AmbiguousMatricesRequireConfiguration", () => ParseError(() => new TextWaferMapParser().Parse(".1\n11\n\n..\n11"), "Ambiguous"));
    Test("ColonFirstCellIsNotHeader", () =>
    {
        var d = new TextWaferMapParser().Parse("M:1\n111", new TextImportOptions { Mode = TextImportMode.Custom }, new[] { new BinRule { Symbol = "M" }, new BinRule { Symbol = ":" }, new BinRule { Symbol = "1" } }).Document;
        Check(d.Height == 2 && d.GetSymbol(1, 0) == ":", "Colon row swallowed");
    });
    Test("StrictHeaderRequiresDeclaredDimensions", () => ParseError(() => new TextWaferMapParser().Parse("DataRow:.1", new TextImportOptions { Mode = TextImportMode.Custom, RowPrefixes = new() { "DataRow:" }, DimensionPolicy = TextDimensionPolicy.StrictHeader }, new[] { new BinRule { Symbol = "." }, new BinRule { Symbol = "1" } }), "Missing"));
    Test("HeaderLikeFirstRowsStayMatrix", () =>
    {
        var rules = new[] { new BinRule { Symbol = "A:B" }, new BinRule { Symbol = "C" } };
        foreach (var format in new[] { TextCellFormat.Whitespace, TextCellFormat.Delimited })
        {
            var text = format == TextCellFormat.Whitespace ? "A:B C\nC C" : "A:B,C\nC,C";
            var d = new TextWaferMapParser().Parse(text, new TextImportOptions { Mode = TextImportMode.Custom, CellFormat = format }, rules).Document;
            Check(d.Height == 2 && d.GetSymbol(0, 0) == "A:B", "Header-like row swallowed");
        }
        ParseError(() => new TextWaferMapParser().Parse("M:Q\n111", new TextImportOptions { Mode = TextImportMode.Custom }, new[] { new BinRule { Symbol = "M" }, new BinRule { Symbol = ":" }, new BinRule { Symbol = "1" } }), "Unknown", 1);
    });
    Test("LiteralHeaderMappingsSupportUnicodeSeparatorsAndPrefixes", () =>
    {
        var options = new TextImportOptions { Mode = TextImportMode.Custom, StartMarker = "START", EndMarker = "END", DimensionPolicy = TextDimensionPolicy.StrictHeader,
            HeaderMappings = new() { new() { Field = TextHeaderField.Device, Alias = "设备" }, new() { Field = TextHeaderField.Columns, Alias = "Cols", Separator = ";", Prefix = "#" }, new() { Field = TextHeaderField.Rows, Alias = "Rows", Separator = ";", Prefix = "#" } } };
        var d = new TextWaferMapParser().Parse("设备:ABC\n#Cols;2\n#Rows;1\nSTART\n11\nEND", options, new[] { new BinRule { Symbol = "1" } }).Document;
        Check(d.Metadata.Device == "ABC" && d.Width == 2 && d.Height == 1, "Literal mappings ignored");
    });
    Test("CustomPrefixAndAlphabet", () =>
    {
        var r = Custom("Customer: 12\nDataRow : .1$X\nDataRow: X$1.\n");
        Check(r.Document.Width == 4 && r.Document.Height == 2 && r.FirstDataLine == 2 && r.LastDataLine == 3 && r.Document.GetSymbol(2, 0) == "$", "Custom map wrong");
    });
    Test("FullSymbolsStayWhole", () => Check(Custom("DataRow:001 ___ $$$ F2", TextCellFormat.Whitespace).Document.GetSymbol(3, 0) == "F2", "Bin split"));
    Test("CsvQuotedAndEmptyFields", () =>
    {
        var d = Custom("DataRow:001,,\"A\"\"B\",", TextCellFormat.Delimited, ".").Document;
        Check(d.Width == 4 && d.GetSymbol(1, 0) == "." && d.GetSymbol(2, 0) == "A\"B" && d.GetSymbol(3, 0) == ".", "CSV positions lost");
        ParseError(() => Custom("DataRow:001,", TextCellFormat.Delimited), "empty", 1);
    });
    Test("UnknownSymbolReportsSourceLine", () => ParseError(() => Custom("DataRow:.1\nDataRow:Q1"), "Unknown", 2));
    Test("RaggedRowsAreRejected", () => ParseError(() => Custom("DataRow:.1\nDataRow:1"), "cells", 2));
    Test("MissingEndMarkerIsRejected", () => ParseError(() => new TextWaferMapParser().Parse("START\n.1", new TextImportOptions { Mode = TextImportMode.Custom, StartMarker = "START", EndMarker = "END" }, new[] { new BinRule { Symbol = "." }, new BinRule { Symbol = "1" } }), "end"));
    Test("BlankRowInsideRegionIsRejected", () => ParseError(() => new TextWaferMapParser().Parse("START\n.1\n\n11\nEND", new TextImportOptions { Mode = TextImportMode.Custom, StartMarker = "START", EndMarker = "END" }, new[] { new BinRule { Symbol = "." }, new BinRule { Symbol = "1" } }), "empty", 3));
    Test("OldProfileDefaultsPreserveRules", () =>
    {
        var path = Path.Combine(root, "old-profile.json");
        File.WriteAllText(path, "{\"Name\":\"Legacy\",\"BinRules\":[{\"Symbol\":\"1\",\"Category\":\"Pass\",\"ColorHex\":\"#123456\"}],\"Display\":{\"CellGap\":0.2}}");
        var profile = new WaferMapSettingsStore().ImportProfile(path);
        Check(profile.TextImport.Mode == TextImportMode.Auto && profile.TextImport.DimensionPolicy == TextDimensionPolicy.ActualMatrix, "Defaults wrong");
        Check(profile.BinRules[0].ColorHex == "#123456" && profile.Display.CellGap == 0.2, "Legacy values changed");
    });
    Test("ImportOptionsRoundTrip", () =>
    {
        var profile = new WaferMapProfile { TextImport = new() { Mode = TextImportMode.Custom, CellFormat = TextCellFormat.Delimited, Delimiter = ",", RowPrefixes = new() { "DataRow:" }, StartMarker = "START", EndMarker = "END", EmptyFieldSymbol = "." } };
        var path = Path.Combine(root, "options.json");
        var store = new WaferMapSettingsStore(); store.ExportProfile(profile, path);
        var copy = store.ImportProfile(path).TextImport;
        Check(copy.Mode == TextImportMode.Custom && copy.Delimiter == "," && copy.RowPrefixes.Single() == "DataRow:" && copy.EndMarker == "END" && copy.EmptyFieldSymbol == ".", "Options lost");
        copy.Clone().RowPrefixes.Clear(); Check(copy.RowPrefixes.Count == 1, "Clone shares list");
    });
    Test("InvalidImportOptionsDoNotReplaceProfile", () =>
    {
        foreach (var options in new[] { "{\"Mode\":99}", "{\"CellFormat\":\"Delimited\",\"Delimiter\":\"\"}", "{\"RowPrefixes\":[\"Data:\",\"Data:\"]}" })
        {
            var path = Path.Combine(root, "invalid-options.json");
            File.WriteAllText(path, "{\"Name\":\"Invalid\",\"TextImport\":" + options + "}");
            try { new WaferMapSettingsStore().ImportProfile(path); throw new Exception("Accepted invalid options"); }
            catch (System.Text.Json.JsonException) { }
        }
    });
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
            ParseError(() => Strict(Input(int.MaxValue, 2, "001")), "limit", 2));
        Test($"{prefix} rejects cell budget excess without integer overflow", () =>
            ParseError(() => Strict(Input(2000, 2001, "001")), "limit", 2));
        Test($"{prefix} accepts dimensions at the cell budget before row validation", () =>
            ParseError(() => Strict(Input(2000, 2000, "001")), "cells", 3));
        Test($"{prefix} rejects zero dimensions", () =>
            ParseError(() => Strict(Input(0, 1, "001")), "positive", 1));
        Test($"{prefix} rejects excess symbols with a parse error", () =>
            ParseError(() => Strict(Input(65537, 1, string.Join(' ', Enumerable.Range(0, 65537)))), "symbol", 3));
        Test($"{prefix} accepts full ushort symbol range", () =>
        {
            var map = Strict(Input(65536, 1, string.Join(' ', Enumerable.Range(0, 65536))));
            Check(map.GetSymbol(65535, 0) == "65535", "Last symbol lost");
        });
        Test($"{prefix} rejects incorrect column count", () =>
            ParseError(() => Strict(Input(2, 1, "001")), "cells", 3));
    }
    Test("Empty RowData row cannot become an empty bin symbol", () =>
        ParseError(() => new TextWaferMapParser().Parse("COLCT:1\nROWCT:1\nRowData:   \n"), "cells", 3));
    Test("Both parser entry points reject oversized text", () =>
    {
        var text = new string(' ', 64 * 1024 * 1024 + 1);
        ParseError(() => new TextWaferMapParser().Parse(text), "limit");
        ParseError(() => new TextWaferMapParser().Parse(text), "limit");
    });
    Test("Compact BCEQU map uses actual dimensions and retains declared dimensions", () =>
    {
        var map = new TextWaferMapParser().Parse("COLCT:172\nROWCT:131\nBCEQU:00\nRowData:....\nRowData:.11.\n");
        Check(map.Width == 4 && map.Height == 2 && map.GetSymbol(1, 1) == "1", "Compact matrix lost");
        Check(map.Metadata.AdditionalHeaders["SourceDeclaredDimensions"] == "172 x 131", "Declared size lost");
        Check(map.Metadata.AdditionalHeaders.ContainsKey("ImportWarning"), "Missing mismatch warning");
    });
    Test("Compact BCEQU map rejects ragged rows", () =>
        ParseError(() => new TextWaferMapParser().Parse("COLCT:4\nROWCT:2\nBCEQU:00\nRowData:....\nRowData:.1.\n"), "cells", 5));
    Test("BCEQU does not split whitespace-delimited multi-character bins", () =>
    {
        var map = new TextWaferMapParser().Parse("COLCT:2\nROWCT:1\nBCEQU:00\nRowData:001 ___\n");
        Check(map.GetSymbol(0, 0) == "001", "Multi-character bin was split");
    });
    Test("Named Row Data headers parse character cells and declared bin categories", () =>
    {
        var map = new TextWaferMapParser().Parse("Format Version:1.0\nColumn Count:4\nRow Count:2\nBinInformation:3, 1, PASS\nBinInformation:6, 1, PASS\nRow Data:....\nRow Data:.36.\n");
        Check(map.Width == 4 && map.Height == 2 && map.GetSymbol(1, 1) == "3", "Wrong character matrix");
        Check(map.Metadata.AdditionalHeaders["BinInformation3"] == "PASS", "Bin category lost");
        Check(map.Metadata.AdditionalHeaders["BinInformation6"] == "PASS", "Repeated BinInformation lost");
    });
    Test("Named Row Data keeps strict dimensions", () =>
        ParseError(() => Strict("Column Count:4\nRow Count:1\nRow Data:...\n"), "cells", 3));
    string Braced(string rows = ".1.\n111", string dimensions = "ROWS = 2\nCOLUMNS = 3", string ending = "}\n}")
        => $"WAFER_MAP = {{\n{dimensions}\nDIES = 4\nMAP = {{\n{rows}\n{ending}\n";
    Test("WAFER_MAP parses compact matrix and preserves source counts", () =>
    {
        var map = new TextWaferMapParser().Parse(Braced());
        Check(map.Width == 3 && map.Height == 2 && map.GetSymbol(1, 0) == "1" && map.GetSymbol(0, 0) == ".", "Wrong braced matrix");
        Check(map.Format == WaferMapFormat.RowData && map.Metadata.AdditionalHeaders["DIES"] == "4", "Source metadata lost");
    });
    Test("WAFER_MAP accepts indentation case and Windows newlines", () =>
    {
        var map = new TextWaferMapParser().Parse(Braced().ToLowerInvariant().Replace("\n", "\r\n").Replace(".1.", "   .1.   "));
        Check(map.CellCount == 6 && map.GetSymbol(2, 1) == "1", "Wrong indented matrix");
    });
    Test("WAFER_MAP rejects ragged rows with source line", () =>
        ParseError(() => Strict(Braced(".1\n111")), "cells", 6));
    Test("WAFER_MAP rejects missing and excess rows", () =>
    {
        ParseError(() => Strict(Braced(".1.")), "rows", 7);
        ParseError(() => Strict(Braced(".1.\n111\n...")), "rows", 8);
    });
    Test("WAFER_MAP rejects incomplete blocks and trailing content", () =>
    {
        ParseError(() => new TextWaferMapParser().Parse(Braced(ending: "}")), "closing");
        ParseError(() => new TextWaferMapParser().Parse(Braced(ending: "}\n}\nextra")), "after", 10);
    });
    Test("WAFER_MAP validates dimensions before matrix allocation", () =>
    {
        ParseError(() => new TextWaferMapParser().Parse(Braced(dimensions: "ROWS = 0\nCOLUMNS = 3")), "positive", 2);
        ParseError(() => new TextWaferMapParser().Parse(Braced(dimensions: "ROWS = 2147483647\nCOLUMNS = 2")), "limit", 3);
        ParseError(() => new TextWaferMapParser().Parse(Braced(dimensions: "ROWS = 2")), "COLUMNS");
    });
    Test("WAFER_MAP rejects duplicate dimensions and internal cell whitespace", () =>
    {
        ParseError(() => new TextWaferMapParser().Parse(Braced(dimensions: "ROWS = 2\nROWS = 2\nCOLUMNS = 3")), "Duplicate", 3);
        ParseError(() => new TextWaferMapParser().Parse(Braced(". 1\n111")), "whitespace", 6);
    });
    string Kpr(string matrix = ".1$\nM8.", string footer = "}\n}", string lotKey = "Lot NO")
        => $"Device Name: TEST\n{lotKey}: LOT1\nWafer ID: W1\nWafer Size: 8\nFlat/Notch: Bottom\nTotal Tested: 4\nTotal Pass: 2\nTotal Fail: 2\n\n{matrix}\n{footer}\n";
    Test("KPR infers compact matrix dimensions and preserves headers and symbols", () =>
    {
        var map = new TextWaferMapParser().Parse(Kpr());
        Check(map.Width == 3 && map.Height == 2 && map.Format == WaferMapFormat.RowData, "Wrong KPR dimensions");
        Check(map.GetSymbol(2, 0) == "$" && map.GetSymbol(0, 1) == "M" && map.GetSymbol(1, 1) == "8", "KPR symbols changed");
        Check(map.Metadata.Device == "TEST" && map.Metadata.LotNo == "LOT1" && map.Metadata.WaferId == "W1", "Identity headers lost");
        Check(map.Metadata.FlatZone == "Bottom" && map.Metadata.HeaderPass == 2 && map.Metadata.HeaderFail == 2, "Summary headers lost");
        Check(map.Metadata.AdditionalHeaders["Total Tested"] == "4", "Source count lost");
    });
    Test("KPR accepts lot aliases indentation case and optional footer", () =>
    {
        foreach (var alias in new[] { "Lot NO", "Lot ID", "Lot No" })
        {
            var map = new TextWaferMapParser().Parse(Kpr(footer: "", lotKey: alias).ToLowerInvariant().Replace(".1$", "   .1$   ").Replace("\n", "\r\n"));
            Check(map.Width == 3 && map.Height == 2 && map.Metadata.LotNo == "lot1", "KPR alias failed");
        }
    });
    Test("KPR rejects ragged rows and whitespace with source line", () =>
    {
        ParseError(() => new TextWaferMapParser().Parse(Kpr(".1$\nM8")), "cells", 11);
        ParseError(() => new TextWaferMapParser().Parse(Kpr(". $\nM8.")), "whitespace", 10);
    });
    Test("KPR rejects content after footer and invalid counts", () =>
    {
        ParseError(() => new TextWaferMapParser().Parse(Kpr(footer: "}\n}\n...")), "after", 14);
        ParseError(() => new TextWaferMapParser().Parse(Kpr().Replace("Total Pass: 2", "Total Pass: bad")), "integer", 7);
        ParseError(() => new TextWaferMapParser().Parse(Kpr().Replace("Total Fail: 2", "Total Fail: -1")), "integer", 8);
    });
    Test("KPR rejects empty matrices and duplicate identity headers", () =>
    {
        ParseError(() => new TextWaferMapParser().Parse(Kpr(matrix: "")), "matrix");
        ParseError(() => new TextWaferMapParser().Parse(Kpr().Replace("Lot NO: LOT1", "Lot NO: LOT1\nLot ID: OTHER")), "Duplicate", 3);
    });
    Test("KPR checks inferred cell budget before conversion", () =>
        ParseError(() => new TextWaferMapParser().Parse(Kpr(new string('.', 2001) + "\n" + string.Join('\n', Enumerable.Repeat(new string('.', 2001), 1999)))), "limit"));
    Test("KPR matrix separator keeps a colon symbol in the first row", () =>
    {
        var map = new TextWaferMapParser().Parse(Kpr("M:1\n111"));
        Check(map.Height == 2 && map.GetSymbol(1, 0) == ":", "First matrix row was treated as a header");
    });
    Test("Classic dimensions take precedence over KPR descriptive headers", () =>
    {
        var text = Kpr("$ K", footer: "").Replace("\n\n$ K", "\nX:2\nY:1\n\n$ K");
        var map = new TextWaferMapParser().Parse(text);
        Check(map.Format == WaferMapFormat.RowData && map.GetSymbol(1, 0) == "K", "Classic map was misclassified");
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
