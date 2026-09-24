using System.IO;
using System.Windows;
using Main.Services;
using WaferMap.ViewModels;
namespace Main;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        MainWindow? window = null;
        var dialogs = new WpfUserDialogService(() => window);
        window = new MainWindow(new WaferMapSession(), dialogs);
        MainWindow = window;
        if (e.Args.Length > 0 && File.Exists(e.Args[0]))
            window.Loaded += async (_, _) => await window.LoadFileAsync(e.Args[0]);
        window.Show();
    }
}
