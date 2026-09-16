using System.IO;
using System.Windows;
using WaferMap.Views;

namespace Main;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var view = (WaferMapView)Content;
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            await view.LoadFileAsync(args[1]);
        }
    }
}
