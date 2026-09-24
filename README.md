# WaferMapTool

Windows WPF WaferMap viewer.

## Architecture

- `Main` is the startup project and owns the window, toolbar, settings panel, status bar, dialogs, and all UI interactions.
- `MainWindow.xaml.cs` contains startup wiring and the settings drawer. The `Files`, `Interaction`, `Configuration`, `Editing`, `Export`, and `Statistics` partial files group the existing event handlers by responsibility.
- `Main/Services` owns the export snapshot and background operation. Export captures document cells, rules, display options, and category visibility before starting a worker; UI objects are never accessed by that worker.
- `WaferMap` is the reusable map library. Its only UI element is `WaferMapControl`; map state and operations are exposed through `IWaferMapSession` and the public parsing, rendering, rule, search, import, export, and save services.

## Requirements

- Windows 10 or later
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

These checks exercise a real WPF dispatcher, duplicate-export rejection, failure recovery, snapshot isolation, CSV output, and both PNG modes. The runner references the production map library and compiles the application's export services directly, without a separate test framework dependency.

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
