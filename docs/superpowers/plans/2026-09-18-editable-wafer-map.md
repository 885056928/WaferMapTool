# Editable WaferMap and Save Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (- [ ]) syntax for tracking.

**Goal:** Add batch chip Bin editing in the right-side Settings panel and format-preserving Save As support for modified WaferMap files.

**Architecture:** Keep WaferMapDocument immutable and create a new document instance after every edit. Add serialization and dirty-state services in WaferMap, then expose them through WaferMapView and the side-panel editor.

**Tech Stack:** C# 13, .NET 10 WPF, SkiaSharp, System.Text.Json, xUnit only in the temporary verification harness.

**Spec:** docs/superpowers/specs/2026-09-18-editable-wafer-map-design.md

## Global Constraints

- The final solution contains exactly Main and WaferMap production projects.
- Main remains a launcher only.
- The side-panel entry is named 设置.
- Chip editing is located in a 芯片编辑 tab.
- Top toolbar keeps existing functions and adds only 保存地图.
- The 100% button stays removed.
- Save As preserves Classic or RowData input format.
- Classic save recalculates PASS and FAIL.
- New bins default to Fail and IsConfirmed=false.
- No multi-step undo is implemented.
- Unsaved changes prompt Save, Discard, or Cancel.
- The temporary test project is removed before the final commit.

---

## File Map

### Production files

- Modify src/WaferMap/Models/WaferMapDocument.cs.
- Create src/WaferMap/Services/WaferMapWriter.cs.
- Modify src/WaferMap/ViewModels/WaferMapSession.cs.
- Modify src/WaferMap/Views/WaferMapView.xaml.
- Modify src/WaferMap/Views/WaferMapView.xaml.cs.

### Temporary tests

- Create tests/WaferMap.Tests/WaferMap.Tests.csproj.
- Create tests/WaferMap.Tests/Editing/WaferMapDocumentEditTests.cs.
- Create tests/WaferMap.Tests/Services/WaferMapWriterTests.cs.
- Create tests/WaferMap.Tests/ViewModels/WaferMapSessionEditTests.cs.
- Delete tests/WaferMap.Tests in Task 5.

---

### Task 1: Add immutable cell editing and format-preserving serialization

**Files:**
- Modify: src/WaferMap/Models/WaferMapDocument.cs
- Create: src/WaferMap/Services/WaferMapWriter.cs
- Create: tests/WaferMap.Tests/WaferMap.Tests.csproj
- Create: tests/WaferMap.Tests/Editing/WaferMapDocumentEditTests.cs
- Create: tests/WaferMap.Tests/Services/WaferMapWriterTests.cs

**Interfaces:**
- Consumes WaferMapDocument, WaferMapMetadata, WaferMapFormat, BinRuleSet, WaferMapStatisticsCalculator.
- Produces WaferMapDocument.WithCellSymbol(IReadOnlyCollection<int> cellIndices, string symbol).
- Produces WaferMapWriter.WriteFileAsync(string path, WaferMapDocument document, BinRuleSet rules, CancellationToken cancellationToken = default) returning Task.

- [ ] **Step 1: Create the temporary xUnit project**

Run:

~~~powershell
dotnet new xunit -n WaferMap.Tests -o tests/WaferMap.Tests -f net10.0
dotnet add tests/WaferMap.Tests/WaferMap.Tests.csproj reference src/WaferMap/WaferMap.csproj
~~~

Change TargetFramework in tests/WaferMap.Tests/WaferMap.Tests.csproj to net10.0-windows.

- [ ] **Step 2: Write failing document-edit tests**

tests/WaferMap.Tests/Editing/WaferMapDocumentEditTests.cs:

~~~csharp
using WaferMap.Parsing;
using Xunit;

namespace WaferMap.Tests.Editing;

public sealed class WaferMapDocumentEditTests
{
    [Fact]
    public void WithCellSymbol_ReplacesSelectedCellsAndKeepsOriginal()
    {
        var original = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ $ K\n");

        var updated = original.WithCellSymbol(new[] { 0, 1 }, "F9");

        Assert.Equal("$", original.GetSymbol(0, 0));
        Assert.Equal("$", original.GetSymbol(1, 0));
        Assert.Equal("F9", updated.GetSymbol(0, 0));
        Assert.Equal("F9", updated.GetSymbol(1, 0));
        Assert.Equal("K", updated.GetSymbol(2, 0));
        Assert.Contains("F9", updated.Symbols);
    }
}
~~~

- [ ] **Step 3: Write failing writer tests**

tests/WaferMap.Tests/Services/WaferMapWriterTests.cs:

~~~csharp
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class WaferMapWriterTests
{
    [Fact]
    public async Task Classic_RoundTripsModifiedDocumentAndRecalculatesCounts()
    {
        var parser = new TextWaferMapParser();
        var document = parser.Parse("DEVICE : TEST\nLot No : LOT1\nWAFERID : W1\nFLAT ZONE : 0 (BOTTOM)\nPASS : 1\nFAIL : 1\nX : 2\nY : 1\n\n$ K\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols, document.Format);
        var modified = document.WithCellSymbol(new[] { 1 }, "$");
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");

        await WaferMapWriter.WriteFileAsync(path, modified, rules);
        var reparsed = parser.Parse(File.ReadAllText(path));

        Assert.Equal("$", reparsed.GetSymbol(0, 0));
        Assert.Equal("$", reparsed.GetSymbol(1, 0));
        Assert.Equal(2, reparsed.Metadata.HeaderPass);
        Assert.Equal(0, reparsed.Metadata.HeaderFail);
    }

    [Fact]
    public async Task RowData_RoundTripsExtendedHeadersAndModifiedCells()
    {
        var parser = new TextWaferMapParser();
        var document = parser.Parse("DEVICE:TEST\nLOT:001\nWAFER:1\nFNLOC:90\nROWCT:1\nCOLCT:2\nXDIES:2\nRowData:001 001\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols, document.Format);
        var modified = document.WithCellSymbol(new[] { 1 }, "999");
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");

        await WaferMapWriter.WriteFileAsync(path, modified, rules);
        var text = File.ReadAllText(path);
        var reparsed = parser.Parse(text);

        Assert.Contains("ROWCT:1", text);
        Assert.Contains("COLCT:2", text);
        Assert.Contains("XDIES:2", text);
        Assert.Contains("RowData:001 999", text);
        Assert.Equal("999", reparsed.GetSymbol(1, 0));
    }
}
~~~

- [ ] **Step 4: Run tests and confirm failure**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~WaferMapDocumentEditTests|FullyQualifiedName~WaferMapWriterTests"
~~~

Expected: compile failure because WithCellSymbol and WaferMapWriter.WriteFileAsync do not exist.

- [ ] **Step 5: Implement WithCellSymbol**

Add to src/WaferMap/Models/WaferMapDocument.cs:

~~~csharp
public WaferMapDocument WithCellSymbol(
    IReadOnlyCollection<int> cellIndices,
    string symbol)
{
    ArgumentNullException.ThrowIfNull(cellIndices);
    ArgumentException.ThrowIfNullOrWhiteSpace(symbol);

    var symbols = Symbols.ToList();
    var symbolId = symbols.IndexOf(symbol);
    if (symbolId < 0)
    {
        symbolId = symbols.Count;
        symbols.Add(symbol);
    }

    var cellIds = (ushort[])_cellSymbolIds.Clone();
    foreach (var index in cellIndices)
    {
        if ((uint)index >= (uint)cellIds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(cellIndices), index, "Cell index is outside the map.");
        }

        cellIds[index] = checked((ushort)symbolId);
    }

    return new WaferMapDocument(Metadata, symbols, cellIds, Format);
}
~~~

- [ ] **Step 6: Implement WaferMapWriter**

Create src/WaferMap/Services/WaferMapWriter.cs with:

~~~csharp
using System.Text;
using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

public static class WaferMapWriter
{
    public static async Task WriteFileAsync(
        string path,
        WaferMapDocument document,
        BinRuleSet rules,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var text = document.Format == WaferMapFormat.RowData
            ? SerializeRowData(document)
            : SerializeClassic(document, rules);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("Save path has no directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await File.WriteAllTextAsync(
                temporaryPath,
                text,
                new UTF8Encoding(false),
                cancellationToken);
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static string SerializeClassic(
        WaferMapDocument document,
        BinRuleSet rules)
    {
        var statistics = WaferMapStatisticsCalculator.Calculate(document, rules);
        var builder = new StringBuilder();
        builder.AppendLine($"DEVICE    : {document.Metadata.Device}");
        builder.AppendLine($"Lot No    : {document.Metadata.LotNo}");
        builder.AppendLine($"WAFERID   : {document.Metadata.WaferId}");
        builder.AppendLine($"FLAT ZONE : {document.Metadata.FlatZone}");
        builder.AppendLine($"PASS      : {statistics.PassCount}");
        builder.AppendLine($"FAIL      : {statistics.FailCount}");
        builder.AppendLine($"X         : {document.Width}");
        builder.AppendLine($"Y         : {document.Height}");
        builder.AppendLine();
        AppendMatrix(builder, document);
        return builder.ToString();
    }

    private static string SerializeRowData(WaferMapDocument document)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"DEVICE:{document.Metadata.Device}");
        builder.AppendLine($"LOT:{document.Metadata.LotNo}");
        builder.AppendLine($"WAFER:{document.Metadata.WaferId}");
        builder.AppendLine($"FNLOC:{document.Metadata.FlatZone}");
        builder.AppendLine($"ROWCT:{document.Height}");
        builder.AppendLine($"COLCT:{document.Width}");

        foreach (var pair in document.Metadata.AdditionalHeaders
                     .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine($"{pair.Key}:{pair.Value}");
        }

        AppendMatrix(builder, document, "RowData:");
        return builder.ToString();
    }

    private static void AppendMatrix(
        StringBuilder builder,
        WaferMapDocument document,
        string? prefix = null)
    {
        for (var y = 0; y < document.Height; y++)
        {
            if (prefix is not null)
            {
                builder.Append(prefix);
            }

            for (var x = 0; x < document.Width; x++)
            {
                if (x > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(document.GetSymbol(x, y));
            }

            builder.AppendLine();
        }
    }
}
~~~

- [ ] **Step 7: Run edit and writer tests**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter "FullyQualifiedName~WaferMapDocumentEditTests|FullyQualifiedName~WaferMapWriterTests"
~~~

Expected: all tests pass.

- [ ] **Step 8: Commit**

~~~powershell
git add src/WaferMap/Models/WaferMapDocument.cs src/WaferMap/Services/WaferMapWriter.cs tests/WaferMap.Tests
git commit -m "feat: add editable wafer map serialization"
~~~

---

### Task 2: Add session edit and dirty-state APIs

**Files:**
- Modify: src/WaferMap/ViewModels/WaferMapSession.cs
- Create: tests/WaferMap.Tests/ViewModels/WaferMapSessionEditTests.cs

**Interfaces:**
- Consumes WaferMapDocument.WithCellSymbol and WaferMapWriter.WriteFileAsync.
- Produces WaferMapSession.IsDirty.
- Produces WaferMapSession.CanSave.
- Produces WaferMapSession.ChangeSelectedCellsBin(string symbol) returning bool.
- Produces WaferMapSession.SaveModifiedAsync(string path, CancellationToken cancellationToken = default) returning Task.

- [ ] **Step 1: Write failing session tests**

tests/WaferMap.Tests/ViewModels/WaferMapSessionEditTests.cs:

~~~csharp
using WaferMap.ViewModels;
using Xunit;

namespace WaferMap.Tests.ViewModels;

public sealed class WaferMapSessionEditTests
{
    [Fact]
    public async Task ChangeSelectedCellsBin_UpdatesDocumentStatisticsAndDirtyState()
    {
        var settings = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        var sample = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/KQ06005_04.txt"));
        var session = new WaferMapSession(settings);
        await session.LoadFileAsync(sample);
        session.SetSelection(new[] { 0 });

        var changed = session.ChangeSelectedCellsBin("F9");

        Assert.True(changed);
        Assert.Equal("F9", session.CurrentDocument!.GetSymbol(0, 0));
        Assert.True(session.IsDirty);
        Assert.True(session.CanSave);
    }

    [Fact]
    public async Task SaveModifiedAsync_WritesFileAndClearsDirtyState()
    {
        var settings = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        var sample = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/KQ06005_04.txt"));
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
        var session = new WaferMapSession(settings);
        await session.LoadFileAsync(sample);
        session.SetSelection(new[] { 0 });
        session.ChangeSelectedCellsBin("F9");

        await session.SaveModifiedAsync(output);

        Assert.True(File.Exists(output));
        Assert.False(session.IsDirty);
        Assert.Equal(Path.GetFullPath(output), session.CurrentFilePath);
    }
}
~~~

- [ ] **Step 2: Run tests and confirm failure**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter FullyQualifiedName~WaferMapSessionEditTests
~~~

Expected: compile failure because IsDirty, CanSave, ChangeSelectedCellsBin, and SaveModifiedAsync do not exist.

- [ ] **Step 3: Implement session state and edit methods**

Add fields and properties to WaferMapSession:

~~~csharp
private bool _isDirty;

public bool IsDirty
{
    get => _isDirty;
    private set
    {
        if (SetProperty(ref _isDirty, value))
        {
            RaisePropertyChanged(nameof(CanSave));
        }
    }
}

public bool CanSave => CurrentDocument is not null && IsDirty;
~~~

Set IsDirty to false after a successful LoadFileAsync, then raise all session properties.

Add methods:

~~~csharp
public bool ChangeSelectedCellsBin(string symbol)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
    if (symbol.Any(char.IsWhiteSpace))
    {
        throw new ArgumentException("Bin symbol cannot contain whitespace.", nameof(symbol));
    }

    if (CurrentDocument is null || _selectedIndices.Count == 0)
    {
        return false;
    }

    var normalized = symbol.Trim();
    var currentSymbols = CurrentDocument.Symbols;
    var changesDocument = _selectedIndices.Any(index =>
        !string.Equals(
            currentSymbols[CurrentDocument.CellSymbolIds.Span[index]],
            normalized,
            StringComparison.Ordinal));

    if (!changesDocument)
    {
        return false;
    }

    CurrentDocument = CurrentDocument.WithCellSymbol(_selectedIndices, normalized);
    CurrentRules.MergeDiscoveredSymbols(CurrentDocument.Symbols, CurrentDocument.Format);
    SetCurrentRules(CurrentRules);
    IsDirty = true;
    RaiseAllProperties();
    return true;
}

public async Task SaveModifiedAsync(
    string path,
    CancellationToken cancellationToken = default)
{
    if (CurrentDocument is null)
    {
        throw new InvalidOperationException("No wafer map is loaded.");
    }

    await WaferMapWriter.WriteFileAsync(
        path,
        CurrentDocument,
        CurrentRules,
        cancellationToken);
    CurrentFilePath = Path.GetFullPath(path);
    IsDirty = false;
    RaiseAllProperties();
}
~~~

Update RaiseAllProperties to raise IsDirty and CanSave.

- [ ] **Step 4: Run session tests**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj --filter FullyQualifiedName~WaferMapSessionEditTests
~~~

Expected: all tests pass.

- [ ] **Step 5: Commit**

~~~powershell
git add src/WaferMap/ViewModels/WaferMapSession.cs tests/WaferMap.Tests
git commit -m "feat: add wafer map edit session state"
~~~

---

### Task 3: Add the 芯片编辑 panel and rename 参数 to 设置

**Files:**
- Modify: src/WaferMap/Views/WaferMapView.xaml
- Modify: src/WaferMap/Views/WaferMapView.xaml.cs

**Interfaces:**
- Consumes WaferMapSession.ChangeSelectedCellsBin.
- Produces OnApplyBinEditClick, RefreshBinEditChoices, and UpdateBinEditState.
- Produces the private record BinChoice(string Symbol, string DisplayText).

- [ ] **Step 1: Rename the side-panel text**

In WaferMapView.xaml, change the vertical TextBlocks in SidePanelToggleButton from 参/数 to 设/置.

- [ ] **Step 2: Add the 芯片编辑 tab**

Add this TabItem before the 选区 tab in WaferMapView.xaml:

~~~xml
<TabItem Header="芯片编辑">
    <StackPanel Margin="14">
        <TextBlock FontSize="16" FontWeight="SemiBold" Text="修改芯片 Bin" />
        <TextBlock x:Name="EditSelectionCountText"
                   Margin="0,8,0,0"
                   Foreground="{StaticResource MutedTextBrush}"
                   Text="尚未选中芯片。" />
        <TextBlock Margin="0,14,0,0" Text="目标 Bin" />
        <ComboBox x:Name="EditTargetBinComboBox"
                  Margin="0,6,0,0"
                  DisplayMemberPath="DisplayText" />
        <TextBlock Margin="0,12,0,0" Text="或输入新的 Bin 符号" />
        <TextBox x:Name="EditNewBinTextBox" Margin="0,6,0,0" />
        <Button x:Name="ApplyBinEditButton"
                Margin="0,14,0,0"
                HorizontalAlignment="Left"
                Click="OnApplyBinEditClick"
                Content="应用修改"
                IsEnabled="False" />
    </StackPanel>
</TabItem>
~~~

- [ ] **Step 3: Implement the inline editor state and edit handler**

In WaferMapView.xaml.cs, add a private record inside WaferMapView:

~~~csharp
private sealed record BinChoice(string Symbol, string DisplayText);
~~~

Add these methods:

~~~csharp
private void RefreshBinEditChoices()
{
    var previousSymbol = (EditTargetBinComboBox.SelectedItem as BinChoice)?.Symbol;
    var choices = _session.RuleRows
        .Select(rule => new BinChoice(
            rule.Symbol,
            $"{rule.Symbol} | {rule.Category} | {rule.DisplayName}"))
        .ToArray();

    EditTargetBinComboBox.ItemsSource = choices;
    EditTargetBinComboBox.SelectedItem =
        choices.FirstOrDefault(choice => string.Equals(
            choice.Symbol,
            previousSymbol,
            StringComparison.Ordinal)) ??
        choices.FirstOrDefault();

    UpdateBinEditState();
}

private void UpdateBinEditState()
{
    var count = _session.SelectedIndices.Count;
    EditSelectionCountText.Text = count == 0
        ? "尚未选中芯片。"
        : $"当前选中 {count:N0} 个芯片。";
    ApplyBinEditButton.IsEnabled = count > 0;
}

private void OnApplyBinEditClick(object sender, RoutedEventArgs e)
{
    var custom = EditNewBinTextBox.Text.Trim();
    var symbol = custom.Length > 0
        ? custom
        : (EditTargetBinComboBox.SelectedItem as BinChoice)?.Symbol;

    if (string.IsNullOrWhiteSpace(symbol) || symbol.Any(char.IsWhiteSpace))
    {
        MessageBox.Show(
            Window.GetWindow(this),
            "Bin 符号不能为空，且不能包含空白字符。",
            "修改失败",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return;
    }

    if (!_session.ChangeSelectedCellsBin(symbol))
    {
        return;
    }

    MapControl.Document = _session.CurrentDocument;
    MapControl.Rules = _session.CurrentRules;
    BindSessionCollections();
    RefreshBinEditChoices();
    UpdateSummary();
    UpdateSelectionStatisticsText();
    MapControl.RequestRender();
}
~~~

Do not call MapControl.InvalidateRendererCache; that method does not exist. Assigning Document and Rules plus RequestRender is the supported refresh path.

- [ ] **Step 4: Wire refresh and selection updates**

- Call RefreshBinEditChoices after the session is loaded, in RefreshAfterRuleSetChange, and in RefreshAfterProfileChange.
- Call UpdateBinEditState from OnMapSelectionChanged, from ClearSelectionAndSearch, and after the selection is cleared during file loading.

- [ ] **Step 5: Build and smoke test**

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
~~~

Expected: build succeeds and 设置 panel contains 芯片编辑.

- [ ] **Step 6: Commit**

~~~powershell
git add src/WaferMap/Views
git commit -m "feat: add chip bin editor panel"
~~~

---

### Task 4: Add top Save Map button and unsaved-change prompts

**Files:**
- Modify: src/WaferMap/Views/WaferMapView.xaml
- Modify: src/WaferMap/Views/WaferMapView.xaml.cs

**Interfaces:**
- Consumes WaferMapSession.IsDirty, CanSave, and SaveModifiedAsync.
- Produces OnSaveMapClick, TrySaveMapAsync, ConfirmContinueWithUnsavedChangesAsync, and OnHostWindowClosing.
- Produces UpdateSaveState.

- [ ] **Step 1: Add the Save Map button and dirty-state status**

In WaferMapView.xaml, add after the rotate button:

~~~xml
<Button x:Name="SaveMapButton"
        Click="OnSaveMapClick"
        Content="保存地图"
        IsEnabled="False" />
~~~

Add a DirtyStateText StatusBarItem before the warning item:

~~~xml
<Separator />
<StatusBarItem>
    <TextBlock x:Name="DirtyStateText" Text="已保存" />
</StatusBarItem>
~~~

- [ ] **Step 2: Implement the asynchronous save workflow**

In WaferMapView.xaml.cs:

~~~csharp
private void UpdateSaveState()
{
    SaveMapButton.IsEnabled = _session.CanSave;
    DirtyStateText.Text = _session.IsDirty ? "已修改，未保存" : "已保存";
}

private async Task<bool> TrySaveMapAsync()
{
    if (!_session.CanSave)
    {
        return false;
    }

    var originalName = _session.CurrentFilePath is null
        ? "wafermap_modified.txt"
        : Path.GetFileNameWithoutExtension(_session.CurrentFilePath) + "_modified.txt";
    var dialog = new SaveFileDialog
    {
        Filter = "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*",
        FileName = originalName,
        AddExtension = true,
        DefaultExt = ".txt"
    };

    if (dialog.ShowDialog(Window.GetWindow(this)) != true)
    {
        return false;
    }

    try
    {
        await _session.SaveModifiedAsync(dialog.FileName);
    }
    catch (Exception exception) when (IsExportException(exception))
    {
        MessageBox.Show(
            Window.GetWindow(this),
            exception.Message,
            "保存失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        return false;
    }

    UpdateSaveState();
    UpdateSummary();
    return true;
}

private async void OnSaveMapClick(object sender, RoutedEventArgs e)
    => await TrySaveMapAsync();
~~~

Call UpdateSaveState in exactly three places: at the end of LoadFileCoreAsync, after ChangeSelectedCellsBin succeeds in OnApplyBinEditClick, and after SaveModifiedAsync succeeds in TrySaveMapAsync.

- [ ] **Step 3: Add the shared unsaved-change confirmation**

Add this helper:

~~~csharp
private async Task<bool> ConfirmContinueWithUnsavedChangesAsync()
{
    if (!_session.IsDirty)
    {
        return true;
    }

    var result = MessageBox.Show(
        Window.GetWindow(this),
        "当前 WaferMap 已修改但尚未保存。是否先保存？",
        "未保存的修改",
        MessageBoxButton.YesNoCancel,
        MessageBoxImage.Warning);

    return result switch
    {
        MessageBoxResult.Yes => await TrySaveMapAsync(),
        MessageBoxResult.No => true,
        _ => false
    };
}
~~~

Route every open operation through exactly one confirmation:

~~~csharp
public Task LoadFileAsync(string path) => LoadFileWithPromptAsync(path);

private async Task LoadFileWithPromptAsync(string path)
{
    if (!await ConfirmContinueWithUnsavedChangesAsync())
    {
        return;
    }

    await LoadFileCoreAsync(path);
}

private async Task ShowOpenFileDialogAsync()
{
    if (!await ConfirmContinueWithUnsavedChangesAsync())
    {
        return;
    }

    var dialog = new OpenFileDialog
    {
        Filter = "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*",
        CheckFileExists = true,
        Multiselect = false
    };

    if (dialog.ShowDialog(Window.GetWindow(this)) == true)
    {
        await LoadFileCoreAsync(dialog.FileName);
    }
}
~~~

Change OnDrop to call LoadFileWithPromptAsync. Do not call ConfirmContinueWithUnsavedChangesAsync inside LoadFileCoreAsync; that would show the prompt twice.

- [ ] **Step 4: Add Window Closing unsaved prompt**

Store the host window and subscribe once to Closing:

~~~csharp
private Window? _hostWindow;
private bool _allowClose;

private void OnLoaded(object sender, RoutedEventArgs e)
{
    _hostWindow = Window.GetWindow(this);
    if (_hostWindow is not null)
    {
        _hostWindow.Closing += OnHostWindowClosing;
    }
}

private async void OnHostWindowClosing(
    object? sender,
    System.ComponentModel.CancelEventArgs e)
{
    if (_allowClose || !_session.IsDirty)
    {
        return;
    }

    e.Cancel = true;
    if (!await ConfirmContinueWithUnsavedChangesAsync())
    {
        return;
    }

    _allowClose = true;
    _hostWindow?.Close();
}
~~~

Add Loaded="OnLoaded" to the UserControl.

- [ ] **Step 5: Build and smoke test**

~~~powershell
dotnet build .\WaferMapTool.sln -c Debug
~~~

Expected: build succeeds; Save Map enables only after editing; Save, Open, drag/drop, command-line load, and Closing share the same dirty-state behavior without duplicate prompts.

- [ ] **Step 6: Commit**

~~~powershell
git add src/WaferMap/Views
git commit -m "feat: add wafer map save workflow"
~~~

---

### Task 5: Final verification and cleanup

**Files:**
- Delete tests/WaferMap.Tests
- Modify README.md if feature documentation is missing.

**Interfaces:**
- Consumes all earlier tasks.
- Produces the final two-project solution.

- [ ] **Step 1: Run the full temporary test suite**

~~~powershell
dotnet test .\tests\WaferMap.Tests\WaferMap.Tests.csproj -c Release
~~~

Expected: all tests pass.

- [ ] **Step 2: Run final Release build**

~~~powershell
dotnet build .\WaferMapTool.sln -c Release
~~~

Expected: zero errors.

- [ ] **Step 3: Remove the temporary tests**

~~~powershell
Remove-Item -LiteralPath .\tests\WaferMap.Tests -Recurse -Force
~~~

- [ ] **Step 4: Verify final solution and repository state**

~~~powershell
dotnet sln .\WaferMapTool.sln list
git ls-files '*.csproj'
git status --short
~~~

Expected: exactly src/Main/Main.csproj and src/WaferMap/WaferMap.csproj.

- [ ] **Step 5: Update README**

Add to the features list:

~~~markdown
- Edit selected die bins in the Settings panel.
- Save modified maps in the original text format.
~~~

- [ ] **Step 6: Commit**

~~~powershell
git add -A
git commit -m "feat: complete wafer map editing workflow"
~~~

---

## Plan Self-Review

### Spec coverage

- Right-side 设置 rename: Task 3.
- 芯片编辑 tab and inline existing/new Bin selection: Task 3.
- Top toolbar Save Map only: Task 4.
- Existing functions retained: Tasks 3 and 4.
- Multi-selection and batch edit: Tasks 2 and 3.
- Immutable document replacement: Task 1.
- Classic and RowData serialization: Task 1.
- Dirty state and Save As: Tasks 2 and 4.
- Save/Discard/Cancel prompts without duplicate dialogs: Task 4.
- Invalid symbols, cancelled Save As, and failed save keep IsDirty: Tasks 1, 2, and 4.
- Final two-project verification: Task 5.

### Type consistency

- WithCellSymbol is defined in Task 1 and used by WaferMapSession in Task 2.
- WaferMapWriter.WriteFileAsync is defined in Task 1 and awaited by WaferMapSession.SaveModifiedAsync in Task 2.
- IsDirty, CanSave, ChangeSelectedCellsBin, and SaveModifiedAsync are defined in Task 2 and used in Tasks 3-4.
- BinChoice is defined and consumed in Task 3; no dynamic or nonexistent OrderedRules API is used.
- Task 3 uses only existing MapControl.Document, Rules, and RequestRender APIs.
- SaveMapButton, DirtyStateText, and UpdateSaveState are defined in Task 4 before use.
- All production paths use the two existing projects; Task 5 removes the temporary test project.

### Placeholder scan

- No TBD, TODO, or deferred implementation markers are present.
- Every code-changing step contains concrete code or exact edits.
- Every task ends with a build or test step and a commit step.
