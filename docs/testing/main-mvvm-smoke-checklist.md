# Main MVVM verification — 2026-09-24

Automated Release checks: BoundaryRegression 22/22, ExportRegression 5/5, MvvmRegression 23/23. Two additional independent sample smoke processes passed. Solution build: zero errors and six existing NU1701 package compatibility warnings. No production projects or dependencies were added.

| Flow | Result and evidence |
| --- | --- |
| Classic and RowData parsing | PASS: both sample files in BoundaryRegression |
| Sample window load and normal close | PASS: separate MvvmRegression --smoke processes, production MainWindow, temporary settings |
| Open command and invalid file/cancel preservation | PASS: Files tests; native file-picker interaction not manually exercised |
| Drag/drop and App command-line launch | NOT VERIFIED manually; one direct hidden App launch was closed too early and did not exit within the smoke timeout, so it is not counted as passed |
| F/R/Ctrl+R/Ctrl+O/Escape with textbox focus | NOT VERIFIED manually; command conditions tested, key routing inspected |
| Search match wrapping, clearing, and highlight | PASS: Search tests; native legend mouse hit testing not manually exercised |
| Selection editing and viewport preservation | PASS: Editing, Files, and Presenter tests; mouse box selection not manually exercised |
| Grid edit immediately followed by export | PASS: real DataGrid editor, pending text in CSV, busy content disabled, busy close rejected |
| Grid edit immediately followed by save/close | Shared committer path and fake failure cases PASS; real grid save/close combination not manually exercised |
| Profiles, replacement rows, failed commit, last-profile protection | PASS: Configuration tests; native deletion prompt not manually exercised |
| PNG full-map/current-view, CSV, failure/retry and duplicate requests | PASS: Export and ExportRegression |
| Close save/discard/cancel; failed or cancelled save | PASS: Files tests; actual window cancel/discard and busy close in Window tests |
| Both dialog bindings | PASS: actual WPF controls update dialog view models |
| Main window binding diagnostics | PASS: all settings tabs realized, WPF warning/error binding trace empty |
| Drawer button and timer, visual rendering and native modal placement | NOT VERIFIED manually; layout/theme retained |

The automated window tests render offscreen and use injected dialogs. They do not prove pixel fidelity, native file-dialog behavior, or mouse/keyboard end-to-end behavior. All test fixtures use temporary settings; the one direct production startup attempt used the normal App composition and is explicitly excluded from automated results.

Run all suites from the repository root:

```powershell
dotnet run --project tests/BoundaryRegression -c Release -- samples/0514.txt samples/KQ06005_04.txt
dotnet run --project tests/ExportRegression -c Release
dotnet run --project tests/MvvmRegression -c Release
dotnet run --project tests/MvvmRegression -c Release -- --smoke samples/0514.txt
dotnet run --project tests/MvvmRegression -c Release -- --smoke samples/KQ06005_04.txt
dotnet build WaferMapTool.sln -c Release --no-restore
git diff --check
```

Known existing limits: PNG export cannot be cancelled and may require substantial memory for large output dimensions. Parser limits do not cap the initial file read. Existing dependency compatibility warnings remain.
