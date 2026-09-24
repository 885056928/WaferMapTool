# WaferMapTool Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (- [ ]) syntax for tracking.

**Goal:** Build the WaferMapTool WPF solution with a minimal Main launcher and a performance-oriented WaferMap class library that parses, renders, inspects, filters, exports, and prints wafer maps.

**Architecture:** Main only hosts WaferMapView. WaferMap owns immutable document models, parsing, rule configuration, statistics, SkiaSharp rendering, viewport math, interaction, export, and print. The final solution contains exactly two production projects; a temporary xUnit project is used only during development and removed before final delivery.

**Tech Stack:** C# on .NET 10, WPF, net10.0-windows, SkiaSharp 4.152.0, SkiaSharp.Views.WPF 4.152.0, System.Text.Json, xUnit only in the temporary test harness.

**Spec:** docs/superpowers/specs/2026-09-16-wafer-map-tool-design.md

## Global Constraints

- The final WaferMapTool.sln must contain exactly two projects: Main and WaferMap.
- Main is the startup project and contains no map business logic.
- Main may reference WaferMap; WaferMap must never reference Main.
- Both production projects target net10.0-windows.
- SkiaSharp versions must both be 4.152.0.
- Row 1 of the input file is displayed at the top and column 1 at the left at 0 degrees.
- '.' defaults to NoDie; '$' defaults to Pass; every other symbol defaults to Fail.
- Header Pass/Fail values are informational; displayed statistics are recalculated from the matrix.
- Rotation supports only 0, 90, 180, and 270 degrees; rotation never changes original coordinates.
- The example fixture is copied to samples/KQ06005_04.txt and remains in the repository.
- CSV output uses UTF-8 with BOM.
- Temporary test code under tests/WaferMap.Tests must be removed before the final acceptance commit.

---

## File Map

### Solution and launcher

- Create WaferMapTool.sln.
- Create or update .gitignore.
- Create src/Main/Main.csproj.
- Create src/Main/App.xaml and src/Main/App.xaml.cs.
- Create src/Main/MainWindow.xaml and src/Main/MainWindow.xaml.cs.

### Domain and services

- Create src/WaferMap/Models/BinCategory.cs.
- Create src/WaferMap/Models/RotationAngle.cs.
- Create src/WaferMap/Models/InteractionMode.cs.
- Create src/WaferMap/Models/BinRule.cs.
- Create src/WaferMap/Models/WaferMapMetadata.cs.
- Create src/WaferMap/Models/WaferMapDocument.cs.
- Create src/WaferMap/Models/WaferMapStatistics.cs.
- Create src/WaferMap/Models/LegendItem.cs.
- Create src/WaferMap/Parsing/WaferMapParseException.cs.
- Create src/WaferMap/Parsing/TextWaferMapParser.cs.
- Create src/WaferMap/Configuration/DisplayOptions.cs.
- Create src/WaferMap/Configuration/WaferMapProfile.cs.
- Create src/WaferMap/Configuration/WaferMapSettings.cs.
- Create src/WaferMap/Configuration/WaferMapSettingsStore.cs.
- Create src/WaferMap/Rules/BinRuleSet.cs.
- Create src/WaferMap/Services/WaferMapStatisticsCalculator.cs.
- Create src/WaferMap/Services/WaferMapSearchService.cs.
- Create src/WaferMap/Services/CsvExportService.cs.
- Create src/WaferMap/Services/PngExportService.cs.
- Create src/WaferMap/Services/WaferPrintService.cs.

### Rendering and view

- Create src/WaferMap/Interaction/CellCoordinate.cs.
- Create src/WaferMap/Interaction/ViewportState.cs.
- Create src/WaferMap/Interaction/RotationMath.cs.
- Create src/WaferMap/Interaction/SelectionService.cs.
- Create src/WaferMap/Rendering/WaferMapRenderOptions.cs.
- Create src/WaferMap/Rendering/WaferMapRenderer.cs.
- Create src/WaferMap/Controls/WaferMapControl.cs.
- Create src/WaferMap/ViewModels/ObservableObject.cs.
- Create src/WaferMap/ViewModels/BinRuleViewModel.cs.
- Create src/WaferMap/ViewModels/LegendItemViewModel.cs.
- Create src/WaferMap/ViewModels/WaferMapSession.cs.
- Create src/WaferMap/Views/BinColorDialog.xaml and code-behind.
- Create src/WaferMap/Views/PrintPreviewWindow.xaml and code-behind.
- Create src/WaferMap/Views/WaferMapView.xaml and code-behind.

### Samples and tests

- Create samples/KQ06005_04.txt.
- Create temporary tests/WaferMap.Tests/WaferMap.Tests.csproj.
- Create temporary tests under tests/WaferMap.Tests.
- Delete tests/WaferMap.Tests in Task 10 after all tests pass.

---

### Task 1: Scaffold the two-project solution

**Files:**
- Create or update .gitignore.
- Create WaferMapTool.sln.
- Create src/Main/Main.csproj.
- Create src/Main/App.xaml and App.xaml.cs.
- Create src/Main/MainWindow.xaml and MainWindow.xaml.cs.
- Create src/WaferMap/WaferMap.csproj.
- Create src/WaferMap/Views/WaferMapView.xaml and WaferMapView.xaml.cs.

**Interfaces:**
- Consumes: nothing.
- Produces: WaferMap.Views.WaferMapView as the public control hosted by Main.

- [ ] **Step 1: Generate the projects and solution**

Run:

~~~powershell
dotnet new wpf -n Main -o src/Main -f net10.0
dotnet new wpflib -n WaferMap -o src/WaferMap -f net10.0
dotnet new sln -n WaferMapTool --format sln
dotnet sln .\WaferMapTool.sln add .\src\Main\Main.csproj .\src\WaferMap\WaferMap.csproj
dotnet add .\src\Main\Main.csproj reference .\src\WaferMap\WaferMap.csproj
dotnet add .\src\WaferMap\WaferMap.csproj package SkiaSharp --version 4.152.0
dotnet add .\src\WaferMap\WaferMap.csproj package SkiaSharp.Views.WPF --version 4.152.0
~~~

- [ ] **Step 2: Replace the generated launcher files**

src/Main/App.xaml:

~~~xml
<Application x:Class="Main.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             StartupUri="MainWindow.xaml">
    <Application.Resources />
</Application>
~~~

src/Main/App.xaml.cs:

~~~csharp
using System.Windows;

namespace Main;

public partial class App : Application
{
}
~~~

src/Main/MainWindow.xaml:

~~~xml
<Window x:Class="Main.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:views="clr-namespace:WaferMap.Views;assembly=WaferMap"
        Title="WaferMapTool"
        Width="1440"
        Height="900"
        MinWidth="1050"
        MinHeight="720"
        WindowStartupLocation="CenterScreen">
    <views:WaferMapView />
</Window>
~~~

src/Main/MainWindow.xaml.cs:

~~~csharp
using System.Windows;

namespace Main;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}
~~~

- [ ] **Step 3: Replace the temporary WaferMap view**

src/WaferMap/Views/WaferMapView.xaml:

~~~xml
<UserControl x:Class="WaferMap.Views.WaferMapView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Grid Background="#11161C">
        <TextBlock HorizontalAlignment="Center"
                   VerticalAlignment="Center"
                   Foreground="#EAF0F6"
                   FontSize="22"
                   Text="WaferMap" />
    </Grid>
</UserControl>
~~~

src/WaferMap/Views/WaferMapView.xaml.cs:

~~~csharp
using System.Windows.Controls;

namespace WaferMap.Views;

public partial class WaferMapView : UserControl
{
    public WaferMapView()
    {
        InitializeComponent();
    }
}
~~~

- [ ] **Step 4: Add repository ignore rules**

.gitignore:

~~~gitignore
bin/
obj/
.vs/
*.user
*.suo
TestResults/
artifacts/
~~~

- [ ] **Step 5: Verify the scaffold builds and starts**

Run:

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
$p = Start-Process dotnet -ArgumentList 'run --project .\src\Main\Main.csproj --no-build' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 3
if ($p.HasExited) { throw "Main exited with code $($p.ExitCode)" }
Stop-Process -Id $p.Id -Force
~~~

Expected: build succeeds; the process remains alive until stopped.

- [ ] **Step 6: Commit**

~~~powershell
git add .gitignore WaferMapTool.sln src
git commit -m "chore: scaffold WaferMapTool solution"
~~~

---

### Task 2: Parse the WaferMap format

**Files:**
- Create samples/KQ06005_04.txt.
- Create src/WaferMap/Models/BinCategory.cs.
- Create src/WaferMap/Models/WaferMapMetadata.cs.
- Create src/WaferMap/Models/WaferMapDocument.cs.
- Create src/WaferMap/Parsing/WaferMapParseException.cs.
- Create src/WaferMap/Parsing/TextWaferMapParser.cs.
- Create tests/WaferMap.Tests/WaferMap.Tests.csproj.
- Create tests/WaferMap.Tests/Parsing/TextWaferMapParserTests.cs.

**Interfaces:**
- Consumes: no earlier production interfaces.
- Produces TextWaferMapParser.Parse(string text) returning WaferMapDocument.
- Produces WaferMapDocument.Width, Height, Metadata, Symbols, GetSymbol(int x, int y), GetSymbolId(int x, int y), and GetCellIndex(int x, int y).

- [ ] **Step 1: Copy the sample fixture**

~~~powershell
New-Item -ItemType Directory -Path .\samples -Force | Out-Null
Copy-Item -LiteralPath 'C:\Users\Administrator\Desktop\KQ06005_04.txt' -Destination '.\samples\KQ06005_04.txt' -Force
~~~

- [ ] **Step 2: Create the temporary test harness and write failing parser tests**

~~~powershell
dotnet new xunit -n WaferMap.Tests -o tests/WaferMap.Tests -f net10.0
dotnet add .\tests\WaferMap.Tests\WaferMap.Tests.csproj reference .\src\WaferMap\WaferMap.csproj
~~~

Change tests/WaferMap.Tests/WaferMap.Tests.csproj TargetFramework to net10.0-windows.

tests/WaferMap.Tests/Parsing/TextWaferMapParserTests.cs:

~~~csharp
using WaferMap.Parsing;
using Xunit;

namespace WaferMap.Tests.Parsing;

public sealed class TextWaferMapParserTests
{
    private static string SamplePath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/KQ06005_04.txt"));

    [Fact]
    public void Parse_SampleFile_ReadsHeaderAndFullMatrix()
    {
        var document = new TextWaferMapParser().Parse(File.ReadAllText(SamplePath));

        Assert.Equal(63, document.Width);
        Assert.Equal(123, document.Height);
        Assert.Equal("KQ06005", document.Metadata.LotNo);
        Assert.Equal("KQ06005_04", document.Metadata.WaferId);
        Assert.Equal(5637, document.Metadata.HeaderPass);
        Assert.Equal(572, document.Metadata.HeaderFail);
        Assert.Equal(7749, document.CellCount);
        Assert.Equal("$", document.GetSymbol(31, 0));
        Assert.Equal(".", document.GetSymbol(0, 0));
    }

    [Fact]
    public void Parse_TrimsTrailingJsonFragmentsAfterMatrix()
    {
        var text = "X : 2\nY : 2\n\n$ .\nK $\n},\n}";
        var document = new TextWaferMapParser().Parse(text);

        Assert.Equal(new[] { "$", ".", "K" }, document.Symbols.OrderBy(x => x));
    }

    [Theory]
    [InlineData("X : 2\nY : 1\n", null)]
    [InlineData("X : 2\nY : 1\n\n$ . K\n", 4)]
    public void Parse_InvalidRow_ThrowsWithLineNumber(string text, int? expectedLine)
    {
        var error = Assert.Throws<WaferMapParseException>(() => new TextWaferMapParser().Parse(text));

        Assert.Equal(expectedLine, error.LineNumber);
    }
}
~~~

- [ ] **Step 3: Run tests and confirm failure**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter FullyQualifiedName~TextWaferMapParserTests
~~~

Expected: compilation fails because parser and model types do not exist.

- [ ] **Step 4: Implement the domain model and parser**

src/WaferMap/Models/BinCategory.cs:

~~~csharp
namespace WaferMap.Models;

public enum BinCategory
{
    NoDie,
    Pass,
    Fail,
    Custom
}
~~~

src/WaferMap/Models/WaferMapMetadata.cs:

~~~csharp
namespace WaferMap.Models;

public sealed record WaferMapMetadata(
    string Device,
    string LotNo,
    string WaferId,
    string FlatZone,
    int? HeaderPass,
    int? HeaderFail,
    int Columns,
    int Rows);
~~~

src/WaferMap/Models/WaferMapDocument.cs:

~~~csharp
namespace WaferMap.Models;

public sealed class WaferMapDocument
{
    private readonly ushort[] _cellSymbolIds;

    public WaferMapDocument(
        WaferMapMetadata metadata,
        IReadOnlyList<string> symbols,
        ushort[] cellSymbolIds)
    {
        Metadata = metadata;
        Symbols = symbols.ToArray();
        _cellSymbolIds = cellSymbolIds;
    }

    public WaferMapMetadata Metadata { get; }
    public int Width => Metadata.Columns;
    public int Height => Metadata.Rows;
    public int CellCount => Width * Height;
    public IReadOnlyList<string> Symbols { get; }
    public ReadOnlyMemory<ushort> CellSymbolIds => _cellSymbolIds;

    public int GetCellIndex(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
        {
            throw new ArgumentOutOfRangeException($"Cell ({x}, {y}) is outside the map.");
        }

        return y * Width + x;
    }

    public ushort GetSymbolId(int x, int y) => _cellSymbolIds[GetCellIndex(x, y)];

    public string GetSymbol(int x, int y) => Symbols[GetSymbolId(x, y)];
}
~~~

src/WaferMap/Parsing/WaferMapParseException.cs:

~~~csharp
namespace WaferMap.Parsing;

public sealed class WaferMapParseException : Exception
{
    public WaferMapParseException(string message, int? lineNumber = null, Exception? innerException = null)
        : base(message, innerException)
    {
        LineNumber = lineNumber;
    }

    public int? LineNumber { get; }
}
~~~

src/WaferMap/Parsing/TextWaferMapParser.cs:

~~~csharp
using System.Globalization;
using System.Text.RegularExpressions;
using WaferMap.Models;

namespace WaferMap.Parsing;

public sealed class TextWaferMapParser
{
    private static readonly Regex HeaderRegex = new(
        @"^\s*(?<key>DEVICE|Lot No|WAFERID|FLAT ZONE|PASS|FAIL|X|Y)\s*:\s*(?<value>.*?)\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public WaferMapDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var headers = new Dictionary<string, (string Value, int Line)>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < lines.Length; index++)
        {
            var match = HeaderRegex.Match(lines[index]);
            if (match.Success)
            {
                headers[match.Groups["key"].Value] = (match.Groups["value"].Value.Trim(), index + 1);
            }
        }

        if (!headers.TryGetValue("X", out var xHeader))
        {
            throw new WaferMapParseException("Missing X header.", null);
        }

        if (!headers.TryGetValue("Y", out var yHeader))
        {
            throw new WaferMapParseException("Missing Y header.", null);
        }

        if (!int.TryParse(xHeader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var columns) || columns <= 0)
        {
            throw new WaferMapParseException("X header must be a positive integer.", xHeader.Line);
        }

        if (!int.TryParse(yHeader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rows) || rows <= 0)
        {
            throw new WaferMapParseException("Y header must be a positive integer.", yHeader.Line);
        }

        var values = new List<(string Symbol, int Line)>(columns * rows);
        var dataStart = Math.Max(xHeader.Line, yHeader.Line);

        for (var lineIndex = dataStart; lineIndex < lines.Length && values.Count < columns * rows; lineIndex++)
        {
            var line = lines[lineIndex];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var row = Regex.Split(line.Trim(), @"\s+");
            if (row.Length != columns)
            {
                throw new WaferMapParseException(
                    $"Expected {columns} map cells but found {row.Length}.",
                    lineIndex + 1);
            }

            foreach (var symbol in row)
            {
                values.Add((symbol, lineIndex + 1));
            }
        }

        if (values.Count != columns * rows)
        {
            throw new WaferMapParseException(
                $"Expected {rows} rows and {columns * rows} cells but found {values.Count} cells.",
                null);
        }

        var symbolIds = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var symbols = new List<string>();
        var cellIds = new ushort[values.Count];

        for (var index = 0; index < values.Count; index++)
        {
            var symbol = values[index].Symbol;
            if (!symbolIds.TryGetValue(symbol, out var symbolId))
            {
                symbolId = checked((ushort)symbols.Count);
                symbolIds.Add(symbol, symbolId);
                symbols.Add(symbol);
            }

            cellIds[index] = symbolId;
        }

        var metadata = new WaferMapMetadata(
            GetHeader(headers, "DEVICE"),
            GetHeader(headers, "Lot No"),
            GetHeader(headers, "WAFERID"),
            GetHeader(headers, "FLAT ZONE"),
            ParseNullableInt(GetHeader(headers, "PASS"), headers.GetValueOrDefault("PASS").Line, "PASS"),
            ParseNullableInt(GetHeader(headers, "FAIL"), headers.GetValueOrDefault("FAIL").Line, "FAIL"),
            columns,
            rows);

        return new WaferMapDocument(metadata, symbols, cellIds);
    }

    private static string GetHeader(
        IReadOnlyDictionary<string, (string Value, int Line)> headers,
        string key)
        => headers.TryGetValue(key, out var header) ? header.Value : string.Empty;

    private static int? ParseNullableInt(string value, int lineNumber, string key)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
        {
            throw new WaferMapParseException($"{key} header must be an integer.", lineNumber);
        }

        return result;
    }
}
~~~

- [ ] **Step 5: Run parser tests**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter FullyQualifiedName~TextWaferMapParserTests
~~~

Expected: all tests pass.

- [ ] **Step 6: Commit**

~~~powershell
git add samples src/WaferMap/Models src/WaferMap/Parsing tests/WaferMap.Tests
git commit -m "feat: parse wafer map text files"
~~~

---

### Task 3: Add configurable Bin rules, statistics, and persisted profiles

**Files:**
- Create src/WaferMap/Models/BinRule.cs.
- Create src/WaferMap/Models/WaferMapStatistics.cs.
- Create src/WaferMap/Models/LegendItem.cs.
- Create src/WaferMap/Rules/BinRuleSet.cs.
- Create src/WaferMap/Configuration/DisplayOptions.cs.
- Create src/WaferMap/Configuration/WaferMapProfile.cs.
- Create src/WaferMap/Configuration/WaferMapSettings.cs.
- Create src/WaferMap/Configuration/WaferMapSettingsStore.cs.
- Create src/WaferMap/Services/WaferMapStatisticsCalculator.cs.
- Create tests/WaferMap.Tests/Rules/BinRuleSetTests.cs.
- Create tests/WaferMap.Tests/Configuration/WaferMapSettingsStoreTests.cs.

**Interfaces:**
- Consumes WaferMapDocument and BinCategory.
- Produces BinRuleSet.CreateDefault(), MergeDiscoveredSymbols(IEnumerable<string>), GetRule(string), and Rules.
- Produces WaferMapStatisticsCalculator.Calculate(WaferMapDocument, BinRuleSet, IReadOnlyCollection<int>? selectedIndices = null) returning WaferMapStatistics.
- Produces WaferMapSettingsStore.Load(), Save(WaferMapSettings), ImportProfile(string), and ExportProfile(WaferMapProfile, string).

- [ ] **Step 1: Write failing rule, statistics, and persistence tests**

tests/WaferMap.Tests/Rules/BinRuleSetTests.cs:

~~~csharp
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Rules;

public sealed class BinRuleSetTests
{
    private static string SamplePath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/KQ06005_04.txt"));

    [Fact]
    public void MergeDiscoveredSymbols_CreatesDefaultCategories()
    {
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(new[] { ".", "$", "K", "F2" });

        Assert.Equal(BinCategory.NoDie, rules.GetRule(".").Category);
        Assert.Equal(BinCategory.Pass, rules.GetRule("$").Category);
        Assert.Equal(BinCategory.Fail, rules.GetRule("K").Category);
        Assert.Equal(BinCategory.Fail, rules.GetRule("F2").Category);
    }

    [Fact]
    public void Calculate_Sample_RecomputesActualCounts()
    {
        var document = new TextWaferMapParser().Parse(File.ReadAllText(SamplePath));
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var stats = WaferMapStatisticsCalculator.Calculate(document, rules);

        Assert.Equal(7749, stats.TotalCells);
        Assert.Equal(1538, stats.NoDieCount);
        Assert.Equal(6211, stats.HasDieCount);
        Assert.Equal(5580, stats.PassCount);
        Assert.Equal(631, stats.FailCount);
        Assert.Equal(146, stats.BinCounts["K"]);
    }

    [Fact]
    public void Calculate_SelectedIndices_UsesOnlySelection()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ K .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var stats = WaferMapStatisticsCalculator.Calculate(document, rules, new[] { 0, 1 });

        Assert.Equal(2, stats.TotalCells);
        Assert.Equal(1, stats.PassCount);
        Assert.Equal(1, stats.FailCount);
        Assert.Equal(0, stats.NoDieCount);
    }
}
~~~

tests/WaferMap.Tests/Configuration/WaferMapSettingsStoreTests.cs:

~~~csharp
using WaferMap.Configuration;
using WaferMap.Models;
using Xunit;

namespace WaferMap.Tests.Configuration;

public sealed class WaferMapSettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsProfile()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "settings.json");
        var store = new WaferMapSettingsStore(path);
        var settings = WaferMapSettings.CreateDefault();
        settings.ActiveProfile.BinRules.Add(new BinRule
        {
            Symbol = "K",
            Category = BinCategory.Custom,
            DisplayName = "Metal short",
            ColorHex = "#123456",
            IsVisible = false,
            IncludeInStatistics = true
        });

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal("K", loaded.ActiveProfile.BinRules.Single().Symbol);
        Assert.Equal(BinCategory.Custom, loaded.ActiveProfile.BinRules.Single().Category);
        Assert.Equal("#123456", loaded.ActiveProfile.BinRules.Single().ColorHex);
    }
}
~~~

- [ ] **Step 2: Run tests and confirm failure**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~BinRuleSetTests|FullyQualifiedName~WaferMapSettingsStoreTests"
~~~

Expected: compilation fails because the rule and configuration types do not exist.

- [ ] **Step 3: Implement rule models and statistics**

src/WaferMap/Models/BinRule.cs:

~~~csharp
namespace WaferMap.Models;

public sealed class BinRule
{
    public string Symbol { get; set; } = string.Empty;
    public BinCategory Category { get; set; } = BinCategory.Fail;
    public string DisplayName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#D32F2F";
    public bool IsVisible { get; set; } = true;
    public bool IncludeInStatistics { get; set; } = true;

    public BinRule Clone() => new()
    {
        Symbol = Symbol,
        Category = Category,
        DisplayName = DisplayName,
        ColorHex = ColorHex,
        IsVisible = IsVisible,
        IncludeInStatistics = IncludeInStatistics
    };
}
~~~

src/WaferMap/Models/WaferMapStatistics.cs:

~~~csharp
namespace WaferMap.Models;

public sealed record WaferMapStatistics(
    int TotalCells,
    int NoDieCount,
    int HasDieCount,
    int PassCount,
    int FailCount,
    int CustomCount,
    IReadOnlyDictionary<string, int> BinCounts)
{
    public double YieldPercent => HasDieCount == 0 ? 0 : PassCount * 100d / HasDieCount;

    public static WaferMapStatistics Empty { get; } = new(
        0, 0, 0, 0, 0, 0, new Dictionary<string, int>());
}
~~~

src/WaferMap/Models/LegendItem.cs:

~~~csharp
namespace WaferMap.Models;

public sealed record LegendItem(
    string Symbol,
    string DisplayName,
    BinCategory Category,
    string ColorHex,
    int Count,
    bool IsVisible);
~~~

src/WaferMap/Rules/BinRuleSet.cs:

~~~csharp
using WaferMap.Models;

namespace WaferMap.Rules;

public sealed class BinRuleSet
{
    private static readonly string[] FailPalette =
    {
        "#E53935", "#FB8C00", "#8E24AA", "#3949AB", "#00ACC1",
        "#7CB342", "#FDD835", "#D81B60", "#6D4C41", "#546E7A",
        "#5E35B1", "#00897B", "#C62828", "#EF6C00", "#AD1457"
    };

    private readonly Dictionary<string, BinRule> _rules = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, BinRule> Rules => _rules;

    public static BinRuleSet CreateDefault() => new();

    public BinRuleSet ReplaceRules(IEnumerable<BinRule> rules)
    {
        _rules.Clear();
        foreach (var rule in rules)
        {
            _rules[rule.Symbol] = rule.Clone();
        }

        return this;
    }

    public BinRuleSet MergeDiscoveredSymbols(IEnumerable<string> symbols)
    {
        var failIndex = _rules.Values.Count(rule => rule.Category == BinCategory.Fail);
        foreach (var symbol in symbols.Distinct(StringComparer.Ordinal))
        {
            if (_rules.ContainsKey(symbol))
            {
                continue;
            }

            var rule = symbol switch
            {
                "." => new BinRule { Symbol = ".", Category = BinCategory.NoDie, DisplayName = "No die", ColorHex = "#2A3038" },
                "$" => new BinRule { Symbol = "$", Category = BinCategory.Pass, DisplayName = "Pass", ColorHex = "#55B96A" },
                _ => new BinRule
                {
                    Symbol = symbol,
                    Category = BinCategory.Fail,
                    DisplayName = symbol,
                    ColorHex = FailPalette[failIndex++ % FailPalette.Length]
                }
            };

            _rules[symbol] = rule;
        }

        return this;
    }

    public BinRule GetRule(string symbol)
    {
        if (_rules.TryGetValue(symbol, out var rule))
        {
            return rule;
        }

        return symbol switch
        {
            "." => new BinRule { Symbol = ".", Category = BinCategory.NoDie, DisplayName = "No die" },
            "$" => new BinRule { Symbol = "$", Category = BinCategory.Pass, DisplayName = "Pass", ColorHex = "#55B96A" },
            _ => new BinRule { Symbol = symbol, Category = BinCategory.Fail, DisplayName = symbol }
        };
    }

    public BinRuleSet Clone() => new BinRuleSet().ReplaceRules(_rules.Values);
}
~~~

src/WaferMap/Services/WaferMapStatisticsCalculator.cs:

~~~csharp
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapStatisticsCalculator
{
    public static WaferMapStatistics Calculate(
        WaferMapDocument document,
        BinRuleSet rules,
        IReadOnlyCollection<int>? selectedIndices = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var binCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var total = 0;
        var noDie = 0;
        var pass = 0;
        var fail = 0;
        var custom = 0;
        var ids = document.CellSymbolIds.Span;
        var indices = selectedIndices ?? Enumerable.Range(0, document.CellCount).ToArray();

        foreach (var index in indices)
        {
            if ((uint)index >= (uint)document.CellCount)
            {
                continue;
            }

            var symbol = document.Symbols[ids[index]];
            var rule = rules.GetRule(symbol);
            if (!rule.IncludeInStatistics)
            {
                continue;
            }

            total++;
            binCounts[symbol] = binCounts.GetValueOrDefault(symbol) + 1;

            switch (rule.Category)
            {
                case BinCategory.NoDie:
                    noDie++;
                    break;
                case BinCategory.Pass:
                    pass++;
                    break;
                case BinCategory.Custom:
                    custom++;
                    break;
                default:
                    fail++;
                    break;
            }
        }

        return new WaferMapStatistics(
    total,
    noDie,
    total - noDie,
    pass,
    fail,
    custom,
    binCounts);
~~~


- [ ] **Step 4: Implement profile persistence**

src/WaferMap/Configuration/DisplayOptions.cs:

~~~csharp
namespace WaferMap.Configuration;

public sealed class DisplayOptions
{
    public bool ShowGrid { get; set; } = true;
    public bool ShowCoordinates { get; set; } = true;
    public bool ShowFlat { get; set; } = true;
    public bool ShowNoDieCells { get; set; } = true;
    public double CellGap { get; set; } = 0.08;
    public string BackgroundColor { get; set; } = "#11161C";
    public string NoDieColor { get; set; } = "#2A3038";
}
~~~

src/WaferMap/Configuration/WaferMapProfile.cs:

~~~csharp
using WaferMap.Models;

namespace WaferMap.Configuration;

public sealed class WaferMapProfile
{
    public string Name { get; set; } = "Default";
    public List<BinRule> BinRules { get; set; } = new();
    public DisplayOptions Display { get; set; } = new();
}
~~~

src/WaferMap/Configuration/WaferMapSettings.cs:

~~~csharp
namespace WaferMap.Configuration;

public sealed class WaferMapSettings
{
    public int Version { get; set; } = 1;
    public string ActiveProfileName { get; set; } = "Default";
    public List<WaferMapProfile> Profiles { get; set; } = new();

    public WaferMapProfile ActiveProfile =>
        Profiles.FirstOrDefault(profile =>
            string.Equals(profile.Name, ActiveProfileName, StringComparison.OrdinalIgnoreCase))
        ?? Profiles[0];

    public static WaferMapSettings CreateDefault()
    {
        var profile = new WaferMapProfile();
        return new WaferMapSettings
        {
            ActiveProfileName = profile.Name,
            Profiles = new List<WaferMapProfile> { profile }
        };
    }
}
~~~

src/WaferMap/Configuration/WaferMapSettingsStore.cs:

~~~csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WaferMap.Configuration;

public sealed class WaferMapSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public WaferMapSettingsStore(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WaferMapTool",
            "settings.json");
    }

    public string SettingsPath { get; }

    public WaferMapSettings Load()
    {
        if (!File.Exists(SettingsPath))
        {
            return WaferMapSettings.CreateDefault();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<WaferMapSettings>(
                File.ReadAllText(SettingsPath),
                JsonOptions);

            if (settings is null || settings.Profiles.Count == 0)
            {
                throw new JsonException("Settings contain no profiles.");
            }

            return settings;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            var backupPath = SettingsPath + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}";
            File.Copy(SettingsPath, backupPath, overwrite: true);
            return WaferMapSettings.CreateDefault();
        }
    }

    public void Save(WaferMapSettings settings)
    {
        var directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = SettingsPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }

    public WaferMapProfile ImportProfile(string path)
    {
        var profile = JsonSerializer.Deserialize<WaferMapProfile>(File.ReadAllText(path), JsonOptions)
            ?? throw new JsonException("Profile file contains no profile.");
        return profile;
    }

    public void ExportProfile(WaferMapProfile profile, string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(profile, JsonOptions));
    }
}
~~~

- [ ] **Step 5: Run rule and persistence tests**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~BinRuleSetTests|FullyQualifiedName~WaferMapSettingsStoreTests"
~~~

Expected: all tests pass.

- [ ] **Step 6: Commit**

~~~powershell
git add src/WaferMap tests/WaferMap.Tests
git commit -m "feat: add wafer map rules and settings"
~~~

---

### Task 4: Implement rotation and viewport math

**Files:**
- Create src/WaferMap/Models/RotationAngle.cs.
- Create src/WaferMap/Models/InteractionMode.cs.
- Create src/WaferMap/Interaction/CellCoordinate.cs.
- Create src/WaferMap/Interaction/RotationMath.cs.
- Create src/WaferMap/Interaction/ViewportState.cs.
- Create src/WaferMap/Services/WaferMapSearchService.cs.
- Create src/WaferMap/Interaction/SelectionService.cs.
- Create tests/WaferMap.Tests/Interaction/RotationMathTests.cs.
- Create tests/WaferMap.Tests/Interaction/ViewportStateTests.cs.
- Create tests/WaferMap.Tests/Interaction/SelectionServiceTests.cs.

**Interfaces:**
- Consumes WaferMapDocument.
- Produces RotationAngle enum with Degrees0, Degrees90, Degrees180, and Degrees270.
- Produces RotationMath.GetDisplaySize(int width, int height, RotationAngle angle) returning CellCoordinate.
- Produces RotationMath.ToDisplay(int x, int y, int width, int height, RotationAngle angle) returning CellCoordinate.
- Produces RotationMath.ToOriginal(int x, int y, int width, int height, RotationAngle angle) returning CellCoordinate.
- Produces ViewportState.ScreenToDisplay, DisplayToScreen, ZoomAt, PanBy, and Fit.
- Produces SelectionService.GetIndices(WaferMapDocument, ViewportState, double startX, double startY, double endX, double endY, double viewportWidth, double viewportHeight) returning IReadOnlyList<int>.

- [ ] **Step 1: Write failing rotation, viewport, and selection tests**

tests/WaferMap.Tests/Interaction/RotationMathTests.cs:

~~~csharp
using WaferMap.Interaction;
using WaferMap.Models;
using Xunit;

namespace WaferMap.Tests.Interaction;

public sealed class RotationMathTests
{
    [Theory]
    [InlineData(RotationAngle.Degrees0, 0, 0, 0, 0)]
    [InlineData(RotationAngle.Degrees90, 0, 0, 2, 0)]
    [InlineData(RotationAngle.Degrees180, 0, 0, 2, 3)]
    [InlineData(RotationAngle.Degrees270, 0, 0, 0, 2)]
    public void ToDisplay_MapsOrigin(RotationAngle angle, int x, int y, int expectedX, int expectedY)
    {
        var result = RotationMath.ToDisplay(x, y, 3, 4, angle);

        Assert.Equal(new CellCoordinate(expectedX, expectedY), result);
    }

    [Theory]
    [InlineData(RotationAngle.Degrees0)]
    [InlineData(RotationAngle.Degrees90)]
    [InlineData(RotationAngle.Degrees180)]
    [InlineData(RotationAngle.Degrees270)]
    public void ToOriginal_ReversesToDisplay(RotationAngle angle)
    {
        var display = RotationMath.ToDisplay(1, 2, 3, 4, angle);
        var original = RotationMath.ToOriginal(display.X, display.Y, 3, 4, angle);

        Assert.Equal(1, original.X);
        Assert.Equal(2, original.Y);
    }
}
~~~

tests/WaferMap.Tests/Interaction/ViewportStateTests.cs:

~~~csharp
using WaferMap.Interaction;
using Xunit;

namespace WaferMap.Tests.Interaction;

public sealed class ViewportStateTests
{
    [Fact]
    public void Fit_CentersDisplayInViewport()
    {
        var viewport = new ViewportState();

        viewport.Fit(displayWidth: 100, displayHeight: 50, viewportWidth: 500, viewportHeight: 400, padding: 20);

        Assert.Equal(50, viewport.CenterX);
        Assert.Equal(25, viewport.CenterY);
        Assert.True(viewport.Zoom > 0);
    }

    [Fact]
    public void ZoomAt_KeepsAnchorUnderCursor()
    {
        var viewport = new ViewportState { Zoom = 1, CenterX = 50, CenterY = 50 };
        var before = viewport.ScreenToDisplay(200, 100, 400, 200);

        viewport.ZoomAt(200, 100, 400, 200, 2);
        var after = viewport.ScreenToDisplay(200, 100, 400, 200);

        Assert.Equal(before.X, after.X, 8);
        Assert.Equal(before.Y, after.Y, 8);
    }
}
~~~

tests/WaferMap.Tests/Interaction/SelectionServiceTests.cs:

~~~csharp
using WaferMap.Interaction;
using WaferMap.Parsing;
using Xunit;

namespace WaferMap.Tests.Interaction;

public sealed class SelectionServiceTests
{
    [Fact]
    public void GetIndices_SelectsCellsInsideDisplayRectangle()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var viewport = new ViewportState { Zoom = 10, CenterX = 1.5, CenterY = 1 };

        var indices = SelectionService.GetIndices(document, viewport, 0, 0, 34, 20, 60, 40);

        Assert.Equal(new[] { 0, 1, 3, 4 }, indices.OrderBy(x => x));
    }
}
~~~

- [ ] **Step 2: Run tests and confirm failure**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~RotationMathTests|FullyQualifiedName~ViewportStateTests|FullyQualifiedName~SelectionServiceTests"
~~~

Expected: compilation fails because interaction types do not exist.

- [ ] **Step 3: Implement rotation and viewport**

src/WaferMap/Models/RotationAngle.cs:

~~~csharp
namespace WaferMap.Models;

public enum RotationAngle
{
    Degrees0 = 0,
    Degrees90 = 90,
    Degrees180 = 180,
    Degrees270 = 270
}
~~~

src/WaferMap/Models/InteractionMode.cs:

~~~csharp
namespace WaferMap.Models;

public enum InteractionMode
{
    Pan,
    Select
}
~~~

src/WaferMap/Interaction/CellCoordinate.cs:

~~~csharp
namespace WaferMap.Interaction;

public readonly record struct CellCoordinate(int X, int Y);
~~~

src/WaferMap/Interaction/RotationMath.cs:

~~~csharp
using WaferMap.Models;

namespace WaferMap.Interaction;

public static class RotationMath
{
    public static CellCoordinate GetDisplaySize(int width, int height, RotationAngle angle)
        => angle is RotationAngle.Degrees90 or RotationAngle.Degrees270
            ? new CellCoordinate(height, width)
            : new CellCoordinate(width, height);

    public static CellCoordinate ToDisplay(int x, int y, int width, int height, RotationAngle angle)
        => angle switch
        {
            RotationAngle.Degrees90 => new CellCoordinate(height - 1 - y, x),
            RotationAngle.Degrees180 => new CellCoordinate(width - 1 - x, height - 1 - y),
            RotationAngle.Degrees270 => new CellCoordinate(y, width - 1 - x),
            _ => new CellCoordinate(x, y)
        };

    public static CellCoordinate ToOriginal(int x, int y, int width, int height, RotationAngle angle)
        => angle switch
        {
            RotationAngle.Degrees90 => new CellCoordinate(y, height - 1 - x),
            RotationAngle.Degrees180 => new CellCoordinate(width - 1 - x, height - 1 - y),
            RotationAngle.Degrees270 => new CellCoordinate(width - 1 - y, x),
            _ => new CellCoordinate(x, y)
        };
}
~~~

src/WaferMap/Interaction/ViewportState.cs:

~~~csharp
using SkiaSharp;
using WaferMap.Models;

namespace WaferMap.Interaction;

public sealed class ViewportState
{
    public double Zoom { get; set; } = 1;
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public RotationAngle Rotation { get; set; } = RotationAngle.Degrees0;

    public void Fit(
        int displayWidth,
        int displayHeight,
        double viewportWidth,
        double viewportHeight,
        double padding = 24)
    {
        var usableWidth = Math.Max(1, viewportWidth - padding * 2);
        var usableHeight = Math.Max(1, viewportHeight - padding * 2);
        Zoom = Math.Clamp(Math.Min(usableWidth / displayWidth, usableHeight / displayHeight), 0.05, 32);
        CenterX = displayWidth / 2d;
        CenterY = displayHeight / 2d;
    }

    public (double X, double Y) DisplayToScreen(double x, double y, double viewportWidth, double viewportHeight)
        => (
            viewportWidth / 2d + (x - CenterX) * Zoom,
            viewportHeight / 2d + (y - CenterY) * Zoom);

    public (double X, double Y) ScreenToDisplay(double x, double y, double viewportWidth, double viewportHeight)
        => (
            CenterX + (x - viewportWidth / 2d) / Zoom,
            CenterY + (y - viewportHeight / 2d) / Zoom);

    public void ZoomAt(
        double x,
        double y,
        double viewportWidth,
        double viewportHeight,
        double factor)
    {
        var anchor = ScreenToDisplay(x, y, viewportWidth, viewportHeight);
        Zoom = Math.Clamp(Zoom * factor, 0.05, 32);
        CenterX = anchor.X - (x - viewportWidth / 2d) / Zoom;
        CenterY = anchor.Y - (y - viewportHeight / 2d) / Zoom;
    }

    public void PanBy(double deltaX, double deltaY)
    {
        CenterX -= deltaX / Zoom;
        CenterY -= deltaY / Zoom;
    }

    public SKMatrix CreateCanvasMatrix(double viewportWidth, double viewportHeight)
    {
        return new SKMatrix
        {
            ScaleX = (float)Zoom,
            ScaleY = (float)Zoom,
            TransX = (float)(viewportWidth / 2d - CenterX * Zoom),
            TransY = (float)(viewportHeight / 2d - CenterY * Zoom),
            Persp2 = 1
        };
    }
}
~~~

- [ ] **Step 4: Implement search and selection**

src/WaferMap/Services/WaferMapSearchService.cs:

~~~csharp
using System.Text.RegularExpressions;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static partial class WaferMapSearchService
{
    [GeneratedRegex(@"^\s*(\d+)\s*[,;]\s*(\d+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CoordinateRegex();

    public static IReadOnlyList<int> Search(
        WaferMapDocument document,
        BinRuleSet rules,
        string query)
    {
        var value = query.Trim();
        if (value.Length == 0)
        {
            return Array.Empty<int>();
        }

        var coordinateMatch = CoordinateRegex().Match(value);
        if (coordinateMatch.Success)
        {
            var x = int.Parse(coordinateMatch.Groups[1].Value);
            var y = int.Parse(coordinateMatch.Groups[2].Value);
            if ((uint)x < (uint)document.Width && (uint)y < (uint)document.Height)
            {
                return new[] { document.GetCellIndex(x, y) };
            }

            return Array.Empty<int>();
        }

        var result = new List<int>();
        for (var index = 0; index < document.CellCount; index++)
        {
            var symbol = document.Symbols[document.CellSymbolIds.Span[index]];
            var rule = rules.GetRule(symbol);
            if (string.Equals(symbol, value, StringComparison.OrdinalIgnoreCase) ||
                rule.DisplayName.Contains(value, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(index);
            }
        }

        return result;
    }
}
~~~

src/WaferMap/Interaction/SelectionService.cs:

~~~csharp
using WaferMap.Models;

namespace WaferMap.Interaction;

public static class SelectionService
{
    public static IReadOnlyList<int> GetIndices(
        WaferMapDocument document,
        ViewportState viewport,
        double startX,
        double startY,
        double endX,
        double endY,
        double viewportWidth,
        double viewportHeight)
    {
        var left = Math.Min(startX, endX);
        var right = Math.Max(startX, endX);
        var top = Math.Min(startY, endY);
        var bottom = Math.Max(startY, endY);
        var result = new List<int>();
        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, viewport.Rotation);

        for (var displayY = 0; displayY < displaySize.Y; displayY++)
        {
            for (var displayX = 0; displayX < displaySize.X; displayX++)
            {
                var topLeft = viewport.DisplayToScreen(displayX, displayY, viewportWidth, viewportHeight);
                var bottomRight = viewport.DisplayToScreen(displayX + 1, displayY + 1, viewportWidth, viewportHeight);
                var cellLeft = Math.Min(topLeft.X, bottomRight.X);
                var cellRight = Math.Max(topLeft.X, bottomRight.X);
                var cellTop = Math.Min(topLeft.Y, bottomRight.Y);
                var cellBottom = Math.Max(topLeft.Y, bottomRight.Y);

                if (cellRight >= left && cellLeft <= right && cellBottom >= top && cellTop <= bottom)
                {
                    var original = RotationMath.ToOriginal(displayX, displayY, document.Width, document.Height, viewport.Rotation);
                    result.Add(document.GetCellIndex(original.X, original.Y));
                }
            }
        }

        return result;
    }
}
~~~

- [ ] **Step 5: Run interaction tests**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~RotationMathTests|FullyQualifiedName~ViewportStateTests|FullyQualifiedName~SelectionServiceTests"
~~~

Expected: all tests pass.

- [ ] **Step 6: Commit**

~~~powershell
git add src/WaferMap tests/WaferMap.Tests
git commit -m "feat: add rotation viewport and selection math"
~~~

---

### Task 5: Build the Skia renderer and interactive map control

**Files:**
- Create src/WaferMap/Rendering/WaferMapRenderOptions.cs.
- Create src/WaferMap/Rendering/WaferMapRenderer.cs.
- Create src/WaferMap/Controls/WaferMapControl.cs.

**Interfaces:**
- Consumes WaferMapDocument, BinRuleSet, ViewportState, RotationMath, and SelectionService.
- Produces WaferMapControl.Document, Rules, RenderOptions, Viewport, InteractionMode, SelectedIndices, SearchMatches, and HighlightedSymbol.
- Produces events CellHovered, SelectionChanged, and ViewportChanged.

- [ ] **Step 1: Add the renderer options and renderer**

src/WaferMap/Rendering/WaferMapRenderOptions.cs:

~~~csharp
namespace WaferMap.Rendering;

public sealed class WaferMapRenderOptions
{
    public bool ShowGrid { get; set; } = true;
    public bool ShowCoordinates { get; set; } = true;
    public bool ShowFlat { get; set; } = true;
    public bool ShowNoDieCells { get; set; } = true;
    public double CellGap { get; set; } = 0.08;
    public string BackgroundColor { get; set; } = "#11161C";
    public string NoDieColor { get; set; } = "#2A3038";
}
~~~

src/WaferMap/Rendering/WaferMapRenderer.cs public entry point:

~~~csharp
public void Draw(
    SKCanvas canvas,
    WaferMapDocument document,
    BinRuleSet rules,
    ViewportState viewport,
    WaferMapRenderOptions options,
    IReadOnlySet<int> selectedIndices,
    IReadOnlySet<int> searchMatches,
    int hoveredIndex,
    int logicalViewportWidth,
    int logicalViewportHeight,
    string? highlightedSymbol = null)
~~~

Implementation requirements:

- Clear with the parsed BackgroundColor.
- Apply viewport.CreateCanvasMatrix(logicalViewportWidth, logicalViewportHeight).
- Convert the four viewport corners with ScreenToDisplay and derive visible display bounds with a two-cell margin.
- Build a Dictionary<string, SKColor> color cache from rules.Rules.
- Reuse SKPaint instances for fill, grid, selection, search, hover, and Flat.
- Iterate only visible display coordinates.
- Convert each display coordinate to the original coordinate with RotationMath.ToOriginal.
- Draw a filled rectangle for every visible rule. Skip cells where IsVisible is false.
- Draw '.' cells only when ShowNoDieCells is true.
- Draw grid lines when ShowGrid is true and viewport.Zoom >= 4.
- Draw coordinate labels when ShowCoordinates is true and viewport.Zoom >= 12.
- Draw selection borders in #FFB300, search matches in #00E5FF, and the hovered cell border in white.
- Rotate the Flat marker with the viewport: bottom at 0 degrees, left at 90, top at 180, right at 270.
- When highlightedSymbol is non-null, draw non-matching visible cells at 25 percent opacity and matching cells at full opacity.
- Expose the helper ParseColor(string hex, SKColor fallback).

- [ ] **Step 2: Implement WaferMapControl**

src/WaferMap/Controls/WaferMapControl.cs must define:

~~~csharp
public sealed class WaferMapControl : SKElement
{
    public WaferMapDocument? Document { get; set; }
    public BinRuleSet Rules { get; set; } = BinRuleSet.CreateDefault();
    public WaferMapRenderOptions RenderOptions { get; } = new();
    public ViewportState Viewport { get; } = new();
    public InteractionMode InteractionMode { get; set; }
    public IReadOnlySet<int> SelectedIndices { get; set; } = new HashSet<int>();
    public IReadOnlySet<int> SearchMatches { get; set; } = new HashSet<int>();
    public string? HighlightedSymbol { get; set; }

    public event EventHandler<CellHoveredEventArgs>? CellHovered;
    public event EventHandler<SelectionChangedEventArgs>? SelectionChanged;
    public event EventHandler? ViewportChanged;

    public void FitToView();
    public void ZoomBy(double factor);
    public void RotateClockwise();
    public void CenterOnCell(int cellIndex, double minimumZoom = 12);
}
~~~

Behavior:

- Set Focusable = true and ClipToBounds = true in the constructor.
- Subscribe to MouseWheel, MouseMove, MouseLeftButtonDown, MouseLeftButtonUp, MouseDown, MouseUp, and SizeChanged.
- Cache ActualWidth and ActualHeight as logical viewport dimensions.
- Use VisualTreeHelper.GetDpi(this) and scale the Skia canvas when IgnorePixelScaling is true.
- In pan mode, left-drag and middle-drag pan.
- In select mode, left-drag draws a selection rectangle and raises SelectionChanged on release.
- Mouse wheel calls Viewport.ZoomAt and raises ViewportChanged.
- Hover uses Viewport.ScreenToDisplay and RotationMath.ToOriginal.
- RotateClockwise advances through 0, 90, 180, 270, 0, preserves the viewport center, and calls FitToView when the display dimensions swap.
- CenterOnCell finds the original coordinate, converts it to display coordinates, sets CenterX and CenterY, raises ViewportChanged, and invalidates the surface.
- Every state change calls InvalidateVisual().
- OnPaintSurface creates a WaferMapRenderer and draws the current document.

Create these event records in the same file:

~~~csharp
public sealed record CellHoveredEventArgs(
    int? CellIndex,
    int X,
    int Y,
    string Symbol,
    BinCategory Category,
    string DisplayName);

public sealed record SelectionChangedEventArgs(IReadOnlyList<int> CellIndices);
~~~

- [ ] **Step 3: Add viewport and rotation status coverage**

The control must expose a method used by the view:

~~~csharp
public string RotationText => $"{(int)Viewport.Rotation}°";
~~~

The control must also expose the current selection drag rectangle only through rendering; the view does not create a second overlay.

- [ ] **Step 4: Build and run a control smoke test**

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
$p = Start-Process dotnet -ArgumentList 'run --project .\src\Main\Main.csproj --no-build' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5
if ($p.HasExited) { throw "Main exited with code $($p.ExitCode)" }
Stop-Process -Id $p.Id -Force
~~~

Expected: the window starts without a XAML or SkiaSharp exception.

- [ ] **Step 5: Commit**

~~~powershell
git add src/WaferMap/Controls src/WaferMap/Rendering
git commit -m "feat: add Skia wafer map rendering"
~~~

---

### Task 6: Build the main map view, file loading, rules, legend, and status panel

**Files:**
- Create src/WaferMap/ViewModels/ObservableObject.cs.
- Create src/WaferMap/ViewModels/BinRuleViewModel.cs.
- Create src/WaferMap/ViewModels/LegendItemViewModel.cs.
- Create src/WaferMap/ViewModels/WaferMapSession.cs.
- Create src/WaferMap/Views/BinColorDialog.xaml and BinColorDialog.xaml.cs.
- Modify src/WaferMap/Views/WaferMapView.xaml and WaferMapView.xaml.cs.

**Interfaces:**
- Consumes parser, rule set, settings store, statistics calculator, renderer, and control.
- Produces a complete WaferMapView UI.
- Produces WaferMapSession.LoadFileAsync(string) returning Task.
- Produces WaferMapSession.ApplyRuleChanges(), CurrentDocument, CurrentRules, Statistics, and SelectionStatistics.

- [ ] **Step 1: Implement observable view-model helpers**

src/WaferMap/ViewModels/ObservableObject.cs:

~~~csharp
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WaferMap.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    protected void RaisePropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
~~~

src/WaferMap/ViewModels/BinRuleViewModel.cs:

~~~csharp
using WaferMap.Models;

namespace WaferMap.ViewModels;

public sealed class BinRuleViewModel : ObservableObject
{
    private BinCategory _category;
    private string _displayName;
    private string _colorHex;
    private bool _isVisible;
    private bool _includeInStatistics;

    public BinRuleViewModel(BinRule rule)
    {
        Symbol = rule.Symbol;
        _category = rule.Category;
        _displayName = rule.DisplayName;
        _colorHex = rule.ColorHex;
        _isVisible = rule.IsVisible;
        _includeInStatistics = rule.IncludeInStatistics;
    }

    public string Symbol { get; }

    public BinCategory Category
    {
        get => _category;
        set { if (SetProperty(ref _category, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public string DisplayName
    {
        get => _displayName;
        set { if (SetProperty(ref _displayName, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public string ColorHex
    {
        get => _colorHex;
        set { if (SetProperty(ref _colorHex, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public bool IsVisible
    {
        get => _isVisible;
        set { if (SetProperty(ref _isVisible, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public bool IncludeInStatistics
    {
        get => _includeInStatistics;
        set { if (SetProperty(ref _includeInStatistics, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public event EventHandler? Changed;

    public BinRule ToRule() => new()
    {
        Symbol = Symbol,
        Category = Category,
        DisplayName = DisplayName,
        ColorHex = ColorHex,
        IsVisible = IsVisible,
        IncludeInStatistics = IncludeInStatistics
    };
}
~~~

src/WaferMap/ViewModels/LegendItemViewModel.cs:

~~~csharp
using WaferMap.Models;

namespace WaferMap.ViewModels;

public sealed class LegendItemViewModel
{
    public required string Symbol { get; init; }
    public required string DisplayName { get; init; }
    public required string ColorHex { get; init; }
    public required BinCategory Category { get; init; }
    public required int Count { get; init; }
    public bool IsVisible { get; init; }
    public string CategoryText => Category switch
    {
        BinCategory.NoDie => "无芯片",
        BinCategory.Pass => "Pass",
        BinCategory.Fail => "Fail",
        _ => "自定义"
    };
}
~~~

- [ ] **Step 2: Implement WaferMapSession**

src/WaferMap/ViewModels/WaferMapSession.cs must expose:

~~~csharp
public sealed class WaferMapSession : ObservableObject
{
    public string? CurrentFilePath { get; private set; }
    public WaferMapDocument? CurrentDocument { get; private set; }
    public BinRuleSet CurrentRules { get; private set; } = BinRuleSet.CreateDefault();
    public WaferMapStatistics Statistics { get; private set; } = WaferMapStatistics.Empty;
    public WaferMapStatistics SelectionStatistics { get; private set; } = WaferMapStatistics.Empty;
    public IReadOnlyList<BinRuleViewModel> RuleRows { get; private set; } = Array.Empty<BinRuleViewModel>();
    public IReadOnlyList<LegendItemViewModel> LegendItems { get; private set; } = Array.Empty<LegendItemViewModel>();

    public async Task LoadFileAsync(string path);
    public void ApplyRuleChanges();
    public void SetSelection(IReadOnlyList<int> indices);
}
~~~

Implementation behavior:

- LoadFileAsync reads with File.ReadAllTextAsync, parses on Task.Run, and replaces the current document only after a successful parse.
- It stores the settings path under %AppData%\WaferMapTool\settings.json.
- It loads the saved profile, clears and merges discovered symbols, and creates rule and legend collections.
- ApplyRuleChanges clones the view-model rules into a new BinRuleSet, recalculates statistics, rebuilds legend items, and raises property changes for all public properties.
- SetSelection calls WaferMapStatisticsCalculator.Calculate with selected indices.

- [ ] **Step 3: Build the complete XAML layout**

src/WaferMap/Views/WaferMapView.xaml top-level structure:

~~~xml
<UserControl x:Class="WaferMap.Views.WaferMapView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:controls="clr-namespace:WaferMap.Controls"
             AllowDrop="True"
             Drop="OnDrop"
             DragOver="OnDragOver">
    <Grid Background="#11161C">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <ToolBarTray Grid.Row="0" Background="#1A222C">
            <ToolBar Background="#1A222C" Foreground="#EAF0F6">
                <Button Content="打开" Click="OnOpenClick" />
                <Separator />
                <Button Content="适应窗口" Click="OnFitClick" />
                <Button Content="100%" Click="OnActualSizeClick" />
                <Button Content="旋转 90°" Click="OnRotateClick" />
                <Button Content="平移" Click="OnPanClick" />
                <Button Content="框选" Click="OnSelectClick" />
                <Separator />
                <TextBox x:Name="SearchBox" Width="150" ToolTip="Bin、显示名称或坐标，例如 31,0" />
                <Button Content="搜索" Click="OnSearchClick" />
                <Button Content="上一个" Click="OnPreviousMatchClick" />
                <Button Content="下一个" Click="OnNextMatchClick" />
                <Separator />
                <Button Content="导出 PNG" Click="OnExportPngClick" />
                <Button Content="导出 CSV" Click="OnExportCsvClick" />
                <Button Content="打印" Click="OnPrintClick" />
            </ToolBar>
        </ToolBarTray>
        <Grid Grid.Row="1">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="340" />
            </Grid.ColumnDefinitions>
            <Border Grid.Column="0" Margin="8" BorderBrush="#33404D" BorderThickness="1">
                <controls:WaferMapControl x:Name="MapControl" />
            </Border>
            <TabControl Grid.Column="1" Margin="0,8,8,8" Background="#18212B" Foreground="#EAF0F6">
                <TabItem Header="概览">
                    <StackPanel Margin="12">
                        <TextBlock x:Name="FileSummaryText" TextWrapping="Wrap" />
                        <TextBlock x:Name="HeaderStatisticsText" Margin="0,12,0,0" TextWrapping="Wrap" />
                        <TextBlock x:Name="ActualStatisticsText" Margin="0,12,0,0" TextWrapping="Wrap" />
                        <TextBlock x:Name="WarningText" Margin="0,12,0,0" Foreground="#FFB300" TextWrapping="Wrap" />
                    </StackPanel>
                </TabItem>
                <TabItem Header="符号规则">
                    <DockPanel Margin="8">
                        <StackPanel DockPanel.Dock="Bottom" Orientation="Horizontal">
                            <Button Content="保存" Click="OnSaveRulesClick" />
                            <Button Content="导入" Click="OnImportRulesClick" />
                            <Button Content="导出" Click="OnExportRulesClick" />
                            <Button Content="恢复默认" Click="OnResetRulesClick" />
                        </StackPanel>
                        <DataGrid x:Name="RulesGrid"
                                  AutoGenerateColumns="False"
                                  CanUserAddRows="False"
                                  SelectionMode="Single">
                            <DataGrid.Columns>
                                <DataGridTextColumn Header="符号" Binding="{Binding Symbol}" IsReadOnly="True" />
                                <DataGridComboBoxColumn Header="分类" SelectedItemBinding="{Binding Category}" />
                                <DataGridTextColumn Header="显示名称" Binding="{Binding DisplayName}" />
                                <DataGridTextColumn Header="颜色" Binding="{Binding ColorHex}" />
                                <DataGridCheckBoxColumn Header="显示" Binding="{Binding IsVisible}" />
                                <DataGridCheckBoxColumn Header="统计" Binding="{Binding IncludeInStatistics}" />
                            </DataGrid.Columns>
                        </DataGrid>
                    </DockPanel>
                </TabItem>
                <TabItem Header="图例">
                    <ListBox x:Name="LegendList" Margin="8">
                        <ListBox.ItemTemplate>
                            <DataTemplate>
                                <StackPanel Orientation="Horizontal" Margin="2">
                                    <Border Width="14" Height="14" Background="{Binding ColorHex}" />
                                    <TextBlock Margin="6,0,0,0" Text="{Binding Symbol}" />
                                    <TextBlock Margin="8,0,0,0" Text="{Binding CategoryText}" />
                                    <TextBlock Margin="8,0,0,0" Text="{Binding Count}" />
                                </StackPanel>
                            </DataTemplate>
                        </ListBox.ItemTemplate>
                    </ListBox>
                </TabItem>
                <TabItem Header="选区">
                    <TextBlock x:Name="SelectionStatisticsText" Margin="12" TextWrapping="Wrap" />
                </TabItem>
            </TabControl>
        </Grid>
        <StatusBar Grid.Row="2" Background="#1A222C" Foreground="#EAF0F6">
            <StatusBarItem>
                <TextBlock x:Name="CursorStatusText" Text="X: -  Y: -  Bin: -" />
            </StatusBarItem>
            <Separator />
            <StatusBarItem>
                <TextBlock x:Name="ViewportStatusText" Text="Zoom: 100%  Rotation: 0°" />
            </StatusBarItem>
            <Separator />
            <StatusBarItem>
                <TextBlock x:Name="SelectionStatusText" Text="Selection: 0" />
            </StatusBarItem>
        </StatusBar>
    </Grid>
</UserControl>
~~~

- [ ] **Step 4: Implement file loading and rule editing behavior**

WaferMapView.xaml.cs must:

- Create one WaferMapSession.
- Bind RulesGrid.ItemsSource to session.RuleRows and LegendList.ItemsSource to session.LegendItems.
- Set MapControl.Document and MapControl.Rules after a successful load.
- OnOpenClick uses OpenFileDialog with filter "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*".
- OnDrop accepts the first .txt file and calls LoadFileAsync.
- LoadFileAsync catches WaferMapParseException, IOException, and UnauthorizedAccessException, shows MessageBox.Show with the exact error text, and leaves the previous map active.
- UpdateSummary displays header stats and recomputed stats and adds a warning when HeaderPass differs from Statistics.PassCount or HeaderFail differs from Statistics.FailCount.
- Rule edit changes call session.ApplyRuleChanges(), update MapControl.Rules, and call MapControl.InvalidateVisual().
- Save, import, export, and reset call the settings store; import and export use JSON file dialogs.

- [ ] **Step 5: Implement the color dialog**

BinColorDialog.xaml contains:

- a preview border bound to the entered color,
- a hex text box,
- a palette of the 15 fail colors plus green, gray, cyan, orange, and purple,
- OK and Cancel buttons.

BinColorDialog.xaml.cs exposes:

~~~csharp
public string SelectedColorHex { get; private set; }
~~~

The dialog validates with SKColor.TryParse; invalid values show a message and do not close.

- [ ] **Step 6: Bind the category combo-box items**

In WaferMapView.xaml.cs after InitializeComponent(), set:

~~~csharp
((DataGridComboBoxColumn)RulesGrid.Columns[1]).ItemsSource = Enum.GetValues<BinCategory>();
~~~

- [ ] **Step 7: Run the view smoke test**

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
$p = Start-Process dotnet -ArgumentList 'run --project .\src\Main\Main.csproj --no-build' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5
if ($p.HasExited) { throw "Main exited with code $($p.ExitCode)" }
Stop-Process -Id $p.Id -Force
~~~

Expected: the toolbar, map surface, rule grid, legend, and status bar render without binding errors.

- [ ] **Step 8: Commit**

~~~powershell
git add src/WaferMap
git commit -m "feat: add wafer map workspace and rule editor"
~~~

---

### Task 7: Add hover, selection, search navigation, legend filtering, and viewport status

**Files:**
- Modify src/WaferMap/Controls/WaferMapControl.cs.
- Modify src/WaferMap/ViewModels/WaferMapSession.cs.
- Modify src/WaferMap/Views/WaferMapView.xaml and WaferMapView.xaml.cs.
- Create tests/WaferMap.Tests/Services/WaferMapSearchServiceTests.cs.

**Interfaces:**
- Consumes renderer, viewport, selection, and session from Tasks 4 through 6.
- Produces fully wired hover, box selection, search, legend filter, and status bar behavior.

- [ ] **Step 1: Write failing search tests**

tests/WaferMap.Tests/Services/WaferMapSearchServiceTests.cs:

~~~csharp
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class WaferMapSearchServiceTests
{
    [Fact]
    public void Search_ByCoordinate_ReturnsOneCell()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "1,1");

        Assert.Equal(new[] { document.GetCellIndex(1, 1) }, result);
    }

    [Fact]
    public void Search_BySymbol_IsCaseInsensitive()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ K k\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "k");

        Assert.Equal(2, result.Count);
    }
}
~~~

- [ ] **Step 2: Run test and confirm current behavior**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter FullyQualifiedName~WaferMapSearchServiceTests
~~~

Expected: the tests pass; if they fail, fix WaferMapSearchService before wiring the UI.

- [ ] **Step 3: Wire WaferMapControl events**

In WaferMapView.xaml.cs:

- On CellHovered, set CursorStatusText.Text to "X: {X}  Y: {Y}  Bin: {Symbol}  {DisplayName}".
- On SelectionChanged, call session.SetSelection(e.CellIndices), set MapControl.SelectedIndices, update SelectionStatusText, and refresh SelectionStatisticsText.
- On ViewportChanged, display "Zoom: {Zoom:P0}  Rotation: {Angle}°".
- On OnSearchClick, call WaferMapSearchService.Search, assign the result to MapControl.SearchMatches, store the match list, and call CenterOnCell for the first match.
- On previous and next click, wrap around the match list and center on the selected match.
- On legend double-click, set MapControl.HighlightedSymbol to the selected legend symbol. A second double-click on the same item clears the highlight.
- On legend PreviewMouseLeftButtonUp, toggle rule visibility by calling OnRuleValueChanged.

- [ ] **Step 4: Wire keyboard and mouse behavior**

- Space temporarily enables pan mode while held.
- Escape clears the current box selection and search highlight.
- F fits the map.
- R rotates clockwise.
- Ctrl+O opens the file dialog.

- [ ] **Step 5: Add highlighted symbol rendering**

Add HighlightedSymbol to WaferMapControl. In WaferMapRenderer.Draw, when the value is non-empty, render non-matching visible cells at 25 percent opacity and matching cells at full opacity.

- [ ] **Step 6: Run build and smoke test**

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj
$p = Start-Process dotnet -ArgumentList 'run --project .\src\Main\Main.csproj --no-build' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5
if ($p.HasExited) { throw "Main exited with code $($p.ExitCode)" }
Stop-Process -Id $p.Id -Force
~~~

Expected: all tests pass and the application remains running.

- [ ] **Step 7: Commit**

~~~powershell
git add src/WaferMap tests/WaferMap.Tests
git commit -m "feat: wire wafer map interaction and filtering"
~~~

---

### Task 8: Add CSV and PNG export

**Files:**
- Create src/WaferMap/Services/CsvExportService.cs.
- Create src/WaferMap/Services/PngExportService.cs.
- Create tests/WaferMap.Tests/Services/CsvExportServiceTests.cs.
- Create tests/WaferMap.Tests/Services/PngExportServiceTests.cs.
- Modify src/WaferMap/Views/WaferMapView.xaml.cs.

**Interfaces:**
- Consumes document, rules, viewport rotation, and renderer.
- Produces CsvExportService.Export(string path, WaferMapDocument, BinRuleSet, RotationAngle).
- Produces PngExportService.Export(...).

- [ ] **Step 1: Write failing CSV and PNG tests**

tests/WaferMap.Tests/Services/CsvExportServiceTests.cs:

~~~csharp
using System.Text;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class CsvExportServiceTests
{
    [Fact]
    public void Export_WritesUtf8BomAndRotatedCoordinates()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "map.csv");
        var document = new TextWaferMapParser().Parse("X : 2\nY : 1\n\n$ K\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        CsvExportService.Export(path, document, rules, RotationAngle.Degrees90);
        var bytes = File.ReadAllBytes(path);
        var text = File.ReadAllText(path, Encoding.UTF8);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Contains("OriginalX,OriginalY,DisplayX,DisplayY,Symbol,Category,DisplayName,IsVisible,IncludeInStatistics", text);
        Assert.Contains("0,0,0,0,$,Pass,Pass,True,True", text);
        Assert.Contains("1,0,0,1,K,Fail,K,True,True", text);
    }
}
~~~

tests/WaferMap.Tests/Services/PngExportServiceTests.cs:

~~~csharp
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class PngExportServiceTests
{
    [Fact]
    public void Export_CreatesNonEmptyPng()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "map.png");
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        PngExportService.Export(
            path,
            document,
            rules,
            RotationAngle.Degrees0,
            scale: 2,
            includeStatistics: true,
            includeLegend: true);

        Assert.True(File.Exists(path));
        Assert.True(new FileInfo(path).Length > 100);
    }
}
~~~

- [ ] **Step 2: Run tests and confirm failure**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~CsvExportServiceTests|FullyQualifiedName~PngExportServiceTests"
~~~

Expected: compilation fails because export services do not exist.

- [ ] **Step 3: Implement CSV export**

src/WaferMap/Services/CsvExportService.cs:

~~~csharp
using System.Text;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class CsvExportService
{
    public static void Export(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation)
    {
        var builder = new StringBuilder();
        builder.AppendLine("OriginalX,OriginalY,DisplayX,DisplayY,Symbol,Category,DisplayName,IsVisible,IncludeInStatistics");

        for (var y = 0; y < document.Height; y++)
        {
            for (var x = 0; x < document.Width; x++)
            {
                var symbol = document.GetSymbol(x, y);
                var rule = rules.GetRule(symbol);
                var display = RotationMath.ToDisplay(x, y, document.Width, document.Height, rotation);
                builder.Append(x).Append(',')
                    .Append(y).Append(',')
                    .Append(display.X).Append(',')
                    .Append(display.Y).Append(',')
                    .Append(Escape(symbol)).Append(',')
                    .Append(rule.Category).Append(',')
                    .Append(Escape(rule.DisplayName)).Append(',')
                    .Append(rule.IsVisible).Append(',')
                    .Append(rule.IncludeInStatistics).AppendLine();
            }
        }

        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Escape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\r') && !value.Contains('\n'))
        {
            return value;
        }

        return '"' + value.Replace("\"", "\"\"") + '"';
    }
}
~~~

- [ ] **Step 4: Implement PNG export**

src/WaferMap/Services/PngExportService.cs:

~~~csharp
using SkiaSharp;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rendering;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class PngExportService
{
    public static void Export(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation,
        int scale,
        bool includeStatistics,
        bool includeLegend)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(scale, 1);
        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, rotation);
        var mapAreaWidth = displaySize.X * 12 * scale;
        var mapAreaHeight = displaySize.Y * 12 * scale;
        var sidePanelWidth = includeStatistics || includeLegend ? 320 * scale : 0;
        var width = mapAreaWidth + sidePanelWidth;
        var height = Math.Max(mapAreaHeight, 500 * scale);

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        var viewport = new ViewportState { Rotation = rotation };
        viewport.Fit(displaySize.X, displaySize.Y, mapAreaWidth, mapAreaHeight, 12 * scale);
        var renderer = new WaferMapRenderer();
        renderer.Draw(
            canvas,
            document,
            rules,
            viewport,
            new WaferMapRenderOptions { BackgroundColor = "#FFFFFF", ShowGrid = true, ShowCoordinates = false },
            new HashSet<int>(),
            new HashSet<int>(),
            -1,
            mapAreaWidth,
            mapAreaHeight);

        if (includeStatistics)
        {
            DrawStatistics(canvas, mapAreaWidth + 20 * scale, 30 * scale, document, rules, scale);
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Open(path, FileMode.Create, FileAccess.Write, FileShare.None);
        data.SaveTo(stream);
    }

    private static void DrawStatistics(
        SKCanvas canvas,
        float x,
        float y,
        WaferMapDocument document,
        BinRuleSet rules,
        int scale)
    {
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var font = new SKFont(SKTypeface.Default, 14 * scale);
        var lines = new[]
        {
            $"Wafer: {document.Metadata.WaferId}",
            $"Pass: {statistics.PassCount}",
            $"Fail: {statistics.FailCount}",
            $"No die: {statistics.NoDieCount}",
            $"Yield: {statistics.YieldPercent:F2}%"
        };

        for (var index = 0; index < lines.Length; index++)
        {
            canvas.DrawText(lines[index], x, y + index * 22 * scale, SKTextAlign.Left, font, paint);
        }
    }
}
~~~

- [ ] **Step 5: Wire toolbar export buttons**

OnExportCsvClick:

- Use SaveFileDialog with filter "CSV (*.csv)|*.csv".
- Call CsvExportService.Export with the current rotation.
- Show a success message with the output path.

OnExportPngClick:

- Use SaveFileDialog with filter "PNG (*.png)|*.png".
- Ask for scale, statistics, and legend options using a small PngExportOptionsDialog inside WaferMapView.xaml or a modal WPF window in the same project.
- Call PngExportService.Export.
- Show a success message with the output path.

- [ ] **Step 6: Run export tests**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~CsvExportServiceTests|FullyQualifiedName~PngExportServiceTests"
~~~

Expected: all tests pass and both files are non-empty.

- [ ] **Step 7: Commit**

~~~powershell
git add src/WaferMap tests/WaferMap.Tests
git commit -m "feat: export wafer maps to CSV and PNG"
~~~

---

### Task 9: Add print preview and printing

**Files:**
- Create src/WaferMap/Services/WaferPrintService.cs.
- Create src/WaferMap/Views/PrintPreviewWindow.xaml and PrintPreviewWindow.xaml.cs.
- Modify src/WaferMap/Views/WaferMapView.xaml.cs.

**Interfaces:**
- Consumes WaferMapDocument, BinRuleSet, WaferMapRenderer, and ViewportState.
- Produces WaferPrintService.CreateDocument(...) returning FixedDocument.
- Produces PrintPreviewWindow.ShowFor(...).

- [ ] **Step 1: Implement print service**

src/WaferMap/Services/WaferPrintService.cs must expose:

~~~csharp
public static FixedDocument CreateDocument(
    WaferMapDocument document,
    BinRuleSet rules,
    RotationAngle rotation,
    PageMediaSize pageSize,
    bool landscape)
~~~

Implementation requirements:

- Create an 88 dpi fixed document.
- Draw a white page with a 40-pixel margin.
- Reserve 140 pixels at the top for title, Lot, Wafer ID, Flat, and statistics.
- Reserve 180 pixels at the right for the legend and Bin counts.
- Render the map to an SKBitmap, convert it to a BitmapSource, and place it in an Image control.
- Use FormattedText for Chinese and English labels.
- Split the map across pages when its height exceeds the available page area.
- Add a footer with Page {n} and the Wafer ID.

- [ ] **Step 2: Implement the preview window**

PrintPreviewWindow.xaml contains:

- a DocumentViewer named PreviewViewer,
- Print and Close buttons,
- paper size and orientation controls.

PrintPreviewWindow.xaml.cs:

- public static void ShowFor(WaferMapDocument document, BinRuleSet rules, RotationAngle rotation, Window? owner)
- Rebuilds the preview when paper size or orientation changes.
- Print uses PrintDialog.PrintDocument.

- [ ] **Step 3: Wire the toolbar button**

OnPrintClick calls:

~~~csharp
PrintPreviewWindow.ShowFor(
    session.CurrentDocument!,
    session.CurrentRules,
    MapControl.Viewport.Rotation,
    Window.GetWindow(this));
~~~

- [ ] **Step 4: Build and run print smoke test**

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
$p = Start-Process dotnet -ArgumentList 'run --project .\src\Main\Main.csproj --no-build' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5
if ($p.HasExited) { throw "Main exited with code $($p.ExitCode)" }
Stop-Process -Id $p.Id -Force
~~~

Expected: the application starts; opening print preview does not throw. On a machine without a printer, the preview still opens and print cancellation is handled.

- [ ] **Step 5: Commit**

~~~powershell
git add src/WaferMap
git commit -m "feat: add wafer map print preview"
~~~

---

### Task 10: Final integration, end-to-end verification, and cleanup

**Files:**
- Modify src/Main/MainWindow.xaml.cs.
- Modify src/WaferMap/Views/WaferMapView.xaml.cs.
- Create README.md.
- Delete tests/WaferMap.Tests.
- Modify .gitignore.

**Interfaces:**
- Consumes all prior tasks.
- Produces the final two-project solution and usage documentation.

- [ ] **Step 1: Add command-line file support**

src/Main/MainWindow.xaml.cs:

~~~csharp
using System.Windows;
using WaferMap.Views;

namespace Main;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var view = (WaferMapView)Content;
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            await view.LoadFileAsync(args[1]);
        }
    }
}
~~~

Expose this method on WaferMapView:

~~~csharp
public async Task LoadFileAsync(string path)
{
    await LoadFileCoreAsync(path);
}
~~~

- [ ] **Step 2: Add README**

README.md:

~~~markdown
# WaferMapTool

Windows WPF WaferMap viewer.

## Requirements

- Windows 10 or later
- .NET 10 Desktop Runtime

## Build

~~~powershell
dotnet build .\WaferMapTool.sln -c Release
~~~

## Run

~~~powershell
dotnet run --project .\src\Main\Main.csproj -c Release
~~~

## Open a map

Use 打开, drag a .txt WaferMap onto the window, or pass a file path:

~~~powershell
dotnet run --project .\src\Main\Main.csproj -c Release -- "H:\maps\KQ06005_04.txt"
~~~

## Features

- Parse WaferMap text files with configurable Bin rules.
- Pan, zoom, fit, rotate, hover, box select, search, and filter.
- Edit Bin category, display name, color, visibility, and statistics inclusion.
- Export PNG and CSV.
- Print preview and printing.
~~~

- [ ] **Step 3: Run the complete temporary verification suite**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj -c Release
dotnet build .\WaferMapTool.sln -c Release
~~~

Expected: all tests pass and the Release build succeeds.

- [ ] **Step 4: Run an end-to-end launcher check**

~~~powershell
$p = Start-Process dotnet -ArgumentList 'run --project .\src\Main\Main.csproj -c Release --no-build -- ".\samples\KQ06005_04.txt"' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 7
if ($p.HasExited) { throw "Main exited with code $($p.ExitCode)" }
Stop-Process -Id $p.Id -Force
~~~

Expected: the process remains alive with the sample loaded.

- [ ] **Step 5: Remove temporary tests and confirm the final solution has two projects**

~~~powershell
Remove-Item -LiteralPath .\tests\WaferMap.Tests -Recurse -Force
$projects = dotnet sln .\WaferMapTool.sln list
$projects
if (($projects | Select-String '\.csproj$').Count -ne 2) { throw 'Solution does not contain exactly two projects.' }
~~~

Expected: exactly src/Main/Main.csproj and src/WaferMap/WaferMap.csproj.

- [ ] **Step 6: Verify final tracking state**

~~~powershell
git status --short
git ls-files '*.csproj'
~~~

Expected: only the two production .csproj files remain in the final working tree.

- [ ] **Step 7: Commit**

~~~powershell
git add -A
git commit -m "feat: complete WaferMapTool application"
~~~

---

## Plan Self-Review

### Spec coverage

- Solution structure: Task 1 and Task 10.
- Text parsing and footer tolerance: Task 2.
- Default and configurable Bin rules: Task 3 and Task 6.
- Header versus recovered statistics: Task 3 and Task 6.
- Performance-first Skia rendering and viewport culling: Task 5.
- Rotation: Task 4, Task 5, and Task 7.
- Hover: Task 7.
- Box selection and statistics: Task 4, Task 6, and Task 7.
- Search and navigation: Task 4 and Task 7.
- Legend filtering and highlighting: Task 7.
- PNG export: Task 8.
- CSV export: Task 8.
- Print preview and printing: Task 9.
- Error handling: Task 2, Task 3, and Task 6.
- Final two-project constraint: Task 10.
- Sample integration: Task 2 and Task 10.

### Type consistency

- WaferMapDocument.GetCellIndex, GetSymbol, and GetSymbolId are defined in Task 2 and reused consistently.
- BinRuleSet.GetRule and CreateDefault are defined in Task 3 and reused in Tasks 4 through 8.
- ViewportState.ScreenToDisplay, DisplayToScreen, ZoomAt, PanBy, and Fit are defined in Task 4 and reused in Tasks 5 through 9.
- SelectionService.GetIndices always includes the viewport dimensions added in Task 4.
- WaferMapStatistics fields are defined in Task 3 and reused in Tasks 5, 8, and 9.
- Export function signatures are defined in Task 8 and called from the UI in Task 8.

### Placeholder scan

- No unfinished placeholder markers, deferred implementation, or unspecified error-handling steps are present.
- Temporary tests are explicitly removed in Task 10, leaving exactly two production projects.
