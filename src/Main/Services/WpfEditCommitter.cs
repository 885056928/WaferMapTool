using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Main.Services;
internal sealed class WpfEditCommitter(DataGrid grid) : IEditCommitter
{
    public bool TryCommit()
    {
        if (Keyboard.FocusedElement is TextBox editor && grid.IsAncestorOf(editor))
            editor.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        return grid.CommitEdit(DataGridEditingUnit.Cell, true)
            && grid.CommitEdit(DataGridEditingUnit.Row, true) && !HasErrors(grid);
    }
    private static bool HasErrors(DependencyObject node)
    {
        if (Validation.GetHasError(node)) return true;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (HasErrors(VisualTreeHelper.GetChild(node, i))) return true;
        return false;
    }
}
