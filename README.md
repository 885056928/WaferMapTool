# WaferMapTool

Windows WPF WaferMap viewer.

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
- Print preview and printing.
