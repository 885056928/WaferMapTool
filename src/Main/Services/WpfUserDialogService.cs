using System.Windows;
using Main.Views;
using Microsoft.Win32;
namespace Main.Services;
internal sealed class WpfUserDialogService(Func<Window?> owner) : IUserDialogService
{
    public string? ChooseFile(FilePurpose purpose, string? suggestedName = null)
    {
        var open = purpose is FilePurpose.OpenMap or FilePurpose.ImportProfile;
        var (extension, filter) = purpose switch
        {
            FilePurpose.ImportProfile or FilePurpose.ExportProfile => (".json", "JSON (*.json)|*.json"),
            FilePurpose.ExportCsv => (".csv", "CSV (*.csv)|*.csv"),
            FilePurpose.ExportPng => (".png", "PNG (*.png)|*.png"),
            _ => (".txt", "晶圆地图文本 (*.txt;*.csv;*.cp1)|*.txt;*.csv;*.cp1|所有文件 (*.*)|*.*")
        };
        FileDialog dialog = open ? new OpenFileDialog { CheckFileExists = true, Multiselect = false } : new SaveFileDialog();
        dialog.Filter = filter; dialog.DefaultExt = extension; dialog.AddExtension = true;
        if (suggestedName is not null) dialog.FileName = suggestedName;
        var window = owner();
        return (window is null ? dialog.ShowDialog() : dialog.ShowDialog(window)) == true ? dialog.FileName : null;
    }
    private MessageBoxResult Show(string title, string message, MessageBoxButton buttons, MessageBoxImage icon)
        => owner() is { } window ? MessageBox.Show(window, message, title, buttons, icon) : MessageBox.Show(message, title, buttons, icon);
    public UnsavedDecision ConfirmUnsavedChanges() => Show("未保存的修改",
        "当前 WaferMap 已修改但尚未保存。是否先保存？", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning) switch
        { MessageBoxResult.Yes => UnsavedDecision.Save, MessageBoxResult.No => UnsavedDecision.Discard, _ => UnsavedDecision.Cancel };
    public bool Confirm(string title, string message) => Show(title, message, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    public void ShowError(string title, string message) => Show(title, message, MessageBoxButton.OK, MessageBoxImage.Error);
    public void ShowInformation(string title, string message) => Show(title, message, MessageBoxButton.OK, MessageBoxImage.Information);
    public string? ChooseColor(string currentColor)
    {
        var dialog = new BinColorDialog(currentColor);
        if (owner() is { } window) dialog.Owner = window;
        return dialog.ShowDialog() == true ? dialog.SelectedColorHex : null;
    }
    public PngDialogResult? ChoosePngOptions()
    {
        var dialog = new PngExportOptionsDialog();
        if (owner() is { } window) dialog.Owner = window;
        return dialog.ShowDialog() == true ? new(dialog.ExportMode, dialog.Scale, dialog.IncludeStatistics, dialog.IncludeLegend) : null;
    }
}
