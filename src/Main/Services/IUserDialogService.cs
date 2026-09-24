using WaferMap.Services;
namespace Main.Services;
internal enum UnsavedDecision { Save, Discard, Cancel }
internal enum FilePurpose { OpenMap, SaveMap, ImportProfile, ExportProfile, ExportCsv, ExportPng }
internal sealed record PngDialogResult(PngExportMode Mode, int Scale, bool IncludeStatistics, bool IncludeLegend);
internal interface IUserDialogService
{
    string? ChooseFile(FilePurpose purpose, string? suggestedName = null);
    UnsavedDecision ConfirmUnsavedChanges();
    bool Confirm(string title, string message);
    void ShowError(string title, string message);
    void ShowInformation(string title, string message);
    string? ChooseColor(string currentColor);
    PngDialogResult? ChoosePngOptions();
}
