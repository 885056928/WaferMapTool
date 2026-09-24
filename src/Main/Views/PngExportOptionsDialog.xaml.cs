using System.Windows;
using Main.Services;
using Main.ViewModels;
using WaferMap.Services;
namespace Main.Views;
public partial class PngExportOptionsDialog : Window
{
    private readonly PngExportOptionsViewModel _viewModel;
    public PngExportOptionsDialog()
    {
        InitializeComponent();
        _viewModel = new(new WpfUserDialogService(() => this));
        DataContext = _viewModel;
        _viewModel.CloseRequested += OnCloseRequested;
        Closed += (_, _) => _viewModel.CloseRequested -= OnCloseRequested;
    }
    public PngExportMode ExportMode => _viewModel.Result?.Mode ?? _viewModel.Mode;
    public int Scale => _viewModel.Result?.Scale ?? 2;
    public bool IncludeStatistics => _viewModel.IncludeStatistics;
    public bool IncludeLegend => _viewModel.IncludeLegend;
    private void OnCloseRequested(object? sender, bool accepted) => DialogResult = accepted;
}
