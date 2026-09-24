using Main.Services;
using Main.ViewModels;
namespace MvvmRegression;
internal sealed class Dialogs : IUserDialogService
{
    public Queue<string?> Paths { get; } = new();
    public Queue<UnsavedDecision> Decisions { get; } = new();
    public List<string> Errors { get; } = new();
    public List<string> Information { get; } = new();
    public bool ConfirmResult { get; set; } = true;
    public string? Color { get; set; }
    public PngDialogResult? Png { get; set; }
    public Action? OnConfirmUnsaved { get; set; }
    public string? ChooseFile(FilePurpose purpose, string? suggestedName = null) => Paths.Count == 0 ? null : Paths.Dequeue();
    public UnsavedDecision ConfirmUnsavedChanges() { OnConfirmUnsaved?.Invoke(); return Decisions.Count == 0 ? UnsavedDecision.Cancel : Decisions.Dequeue(); }
    public bool Confirm(string title, string message) => ConfirmResult;
    public void ShowError(string title, string message) => Errors.Add(title + ": " + message);
    public void ShowInformation(string title, string message) => Information.Add(message);
    public string? ChooseColor(string currentColor) => Color;
    public PngDialogResult? ChoosePngOptions() => Png;
}
internal sealed class Edits : IEditCommitter
{
    public bool CanCommit { get; set; } = true;
    public Action? OnCommit { get; set; }
    public bool TryCommit() { if (CanCommit) OnCommit?.Invoke(); return CanCommit; }
}
internal static class DialogTests
{
    [Case("Dialogs")]
    public static void PngValidatesAndCancels()
    {
        var dialogs = new Dialogs();
        foreach (var invalid in new[] { "0", "-1", "x", "2147483648" })
        {
            var vm = new PngExportOptionsViewModel(dialogs) { ScaleText = invalid };
            vm.ConfirmCommand.Execute(null); Assert.That(vm.Result is null);
        }
        Assert.That(dialogs.Errors.Count == 4);
        var valid = new PngExportOptionsViewModel(dialogs) { ScaleText = "2" };
        var closed = false; valid.CloseRequested += (_, ok) => closed = ok;
        valid.ConfirmCommand.Execute(null);
        Assert.That(closed && valid.Result?.Scale == 2);
        var cancelled = new PngExportOptionsViewModel(dialogs);
        cancelled.CancelCommand.Execute(null);
        Assert.That(cancelled.Result is null);
    }
    [Case("Dialogs")]
    public static void ColorNormalizesAndRejectsInvalid()
    {
        var dialogs = new Dialogs();
        var vm = new BinColorDialogViewModel(dialogs, "#123456");
        vm.ColorText = "bad color"; vm.ConfirmCommand.Execute(null);
        Assert.That(vm.Result is null && dialogs.Errors.Count == 1);
        vm.ColorText = "#80123456"; vm.ConfirmCommand.Execute(null);
        Assert.That(vm.Result == "#80123456");
        vm.SelectPaletteCommand.Execute("#aabbcc"); vm.ConfirmCommand.Execute(null);
        Assert.That(vm.Result == "#AABBCC");
    }
}
