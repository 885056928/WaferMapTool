using System.Windows;
using Main.Services;
using Main.ViewModels;
namespace Main.Views;
public partial class BinColorDialog : Window
{
    private readonly BinColorDialogViewModel _viewModel;
    public BinColorDialog() : this("#D32F2F") { }
    public BinColorDialog(string currentColor)
    {
        InitializeComponent();
        _viewModel = new(new WpfUserDialogService(() => this), currentColor);
        DataContext = _viewModel;
        _viewModel.CloseRequested += OnCloseRequested;
        Closed += (_, _) => _viewModel.CloseRequested -= OnCloseRequested;
    }
    public string SelectedColorHex => _viewModel.Result ?? _viewModel.ColorText;
    private void OnCloseRequested(object? sender, bool accepted) => DialogResult = accepted;
}
