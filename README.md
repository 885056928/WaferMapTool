# WaferMapTool

Windows WPF WaferMap viewer.

## Architecture

- `Main` uses lightweight MVVM without an additional framework. `App` composes the session, dialogs, window, presenter, and view models.
- `MainWindowViewModel` coordinates opening, saving, closing, and exporting through a shared operation state. Configuration, editing, search, statistics, and dialog inputs have dedicated view models.
- XAML binds state and commands. `MainWindow.xaml.cs` retains only drag/drop, focus-sensitive keyboard routing, legend hit testing, drawer timing, and the asynchronous close bridge. `WaferMapPresenter` owns map control access; `WpfEditCommitter` commits pending grid input before file/profile operations.
- `Main/Services` owns the export snapshot and background operation. Export captures document cells, rules, display options, and category visibility before starting a worker; UI objects are never accessed by that worker.
- `WaferMap` is the reusable map library. Its only UI element is `WaferMapControl`; map state and operations are exposed through `IWaferMapSession` and the public parsing, rendering, rule, search, import, export, and save services.

## Requirements

- Windows 10 version 2004 (build 19041) or later
- .NET 10 Desktop Runtime

## Build

```powershell
dotnet build .\WaferMapTool.sln -c Release
```

## Run

```powershell
dotnet run --project .\src\Main\Main.csproj -c Release
```

## Supported text formats

- Classic: X/Y header followed by a whitespace-separated matrix.
- RowData: COLCT/ROWCT headers followed by `RowData:` matrix rows. Default semantics are `___` = no die, `001` = Pass, and `$$$` = picked die excluded from Pass/Fail and yield statistics.

保存 Classic 和 RowData 文件时，会在矩阵前写入可选的 `WaferMapToolRules` JSON 扩展头，用于还原各 Bin 的分类与统计规则；软件仍可打开不含该扩展头的旧文件。

良率仅使用参与良率计算的 Pass 数除以参与良率计算的非空芯片数；排除良率不会减少分类总数，全部排除时良率为 0%。

Parser limits: 4,000,000 cells, 67,108,864 UTF-16 characters, and 65,536 distinct bin symbols per map. Limits are checked before matrix allocations; invalid dimensions and excess symbols produce parse errors. RowData headers accept whitespace around the colon. These parser limits do not bound the initial file read or PNG export memory.

Unreadable or invalid settings fall back to defaults even if backup fails. Successful recovery backups have unique filenames; a failed backup is reported without claiming a backup exists.

## Regression checks

Run the dependency-free regression runner (compiles the production parsing, model, and configuration sources directly):

```powershell
dotnet run --project .\tests\BoundaryRegression -- .\samples\0514.txt .\samples\KQ06005_04.txt
```

It checks real file-lock recovery, backup preservation, parsing boundaries, and both sample formats. Failures return a nonzero exit code. The application solution retains its two production projects.

Run export checks on Windows with the .NET Desktop Runtime:

```powershell
dotnet run --project .\tests\ExportRegression -c Release
```

These checks exercise a real WPF dispatcher, duplicate-export rejection, failure recovery, snapshot isolation, CSV output, and both PNG modes. The runner references the production Main assembly, without a separate test framework dependency.

Run MVVM and real-window binding checks:

```powershell
dotnet run --project .\tests\MvvmRegression -c Release
dotnet run --project .\tests\MvvmRegression -c Release -- --group Window
dotnet run --project .\tests\MvvmRegression -c Release -- --smoke samples/0514.txt
dotnet run --project .\tests\MvvmRegression -c Release -- --smoke samples/KQ06005_04.txt
```

The runner uses a real STA dispatcher and temporary settings. It checks commands, profile rules, search/editing, save/close decisions, background exports, actual DataGrid pending input, and window bindings. The sample smoke mode creates the production window with injected temporary settings and waits for its normal close; it is not a substitute for manual App startup or visual inspection. See [the verification checklist](docs/testing/main-mvvm-smoke-checklist.md) for coverage and remaining manual checks.

The WPF projects target `net10.0-windows10.0.19041.0` to select the modern .NET assets supplied by SkiaSharp.Views.WPF 4.152.0. Keep application, library, and WPF test targets aligned; an unspecified Windows platform version falls back to legacy Framework assets and produces NU1701 warnings.

## Open a map

Use 打开, drag a .txt WaferMap onto the window, or pass a file path:

```powershell
dotnet run --project .\src\Main\Main.csproj -c Release -- "H:\maps\KQ06005_04.txt"
```

## Features

- Parse WaferMap text files with configurable Bin rules.
- Edit selected die bins in the Settings panel.
- Save modified maps in the original text format.
- Pan, zoom, fit, rotate, hover, box select, search, and filter.
- Edit Bin category, display name, color, visibility, and statistics inclusion.
- Export PNG and CSV.

CSV/PNG rendering and file writing run in the background. While exporting, the status bar shows “正在导出，请稍候…”, and editing, opening files, repeat exports, and window closing are blocked until the operation finishes. Success and failure both restore normal interaction. There is no mid-export cancellation, and full-map PNG memory requirements still grow with output dimensions and scale.
