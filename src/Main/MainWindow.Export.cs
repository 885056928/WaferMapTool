using System.IO;
using System.Windows;
using Main.Views;
using Main.Services;
using Microsoft.Win32;
using WaferMap.Services;

namespace Main;

public partial class MainWindow
{
    private async void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _isPromptingLoad) return;
        var document = MapControl.Document;
        if (document is null)
        {
            return;
        }

        try
        {
            CommitRuleEdits();
            ApplyRuleChanges();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = CreateExportFileName(".csv")
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            var snapshot = new MapExportSnapshot(document, _session.CurrentRules, new PngExportOptions
            {
                Rotation = MapControl.Viewport.Rotation,
                RenderOptions = new WaferMap.Rendering.WaferMapRenderOptions
                {
                    InvertX = MapControl.Viewport.InvertX,
                    InvertY = MapControl.Viewport.InvertY,
                    CategoryVisibility = _session.CategoryVisibility
                }
            });
            var path = dialog.FileName;
            if (await _exportOperation.RunAsync(() => snapshot.ExportCsv(path)))
            {
                ShowExportSuccess(path);
            }
        }
        catch (Exception exception) when (IsExportException(exception))
        {
            ShowExportError(exception.Message);
        }
    }

    private async void OnExportPngClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _isPromptingLoad) return;
        var document = MapControl.Document;
        if (document is null)
        {
            return;
        }

        try
        {
            CommitRuleEdits();
            ApplyRuleChanges();
        }
        catch (Exception exception) when (IsConfigurationException(exception))
        {
            ShowConfigurationError(exception.Message);
            return;
        }

        var saveDialog = new SaveFileDialog
        {
            Filter = "PNG (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true,
            FileName = CreateExportFileName(".png")
        };

        if (saveDialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        var optionsDialog = new PngExportOptionsDialog();
        if (Window.GetWindow(this) is { } owner)
        {
            optionsDialog.Owner = owner;
        }

        if (optionsDialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var snapshot = new MapExportSnapshot(
                document,
                _session.CurrentRules,
                new PngExportOptions
                {
                    Mode = optionsDialog.ExportMode,
                    Rotation = MapControl.Viewport.Rotation,
                    Scale = optionsDialog.Scale,
                    IncludeStatistics = optionsDialog.IncludeStatistics,
                    IncludeLegend = optionsDialog.IncludeLegend,
                    ViewportZoom = MapControl.Viewport.Zoom,
                    ViewportCenterX = MapControl.Viewport.CenterX,
                    ViewportCenterY = MapControl.Viewport.CenterY,
                    LogicalViewportWidth = Math.Max(1, (int)Math.Round(MapControl.ActualWidth)),
                    LogicalViewportHeight = Math.Max(1, (int)Math.Round(MapControl.ActualHeight)),
                    RenderOptions = MapControl.RenderOptions
                });
            var path = saveDialog.FileName;
            if (await _exportOperation.RunAsync(() => snapshot.ExportPng(path)))
            {
                ShowExportSuccess(path);
            }
        }
        catch (Exception exception) when (IsExportException(exception))
        {
            ShowExportError(exception.Message);
        }
    }

    private void OnExportStateChanged(object? sender, EventArgs e)
    {
        IsEnabled = !IsBusy;
        UpdateSaveState();
    }

    private string CreateExportFileName(string extension)
    {
        var baseName = string.IsNullOrWhiteSpace(_session.CurrentFilePath)
            ? "WaferMap"
            : Path.GetFileNameWithoutExtension(_session.CurrentFilePath);
        return $"{baseName}_export{extension}";
    }

    private void ShowExportSuccess(string path)
        => MessageBox.Show(
            Window.GetWindow(this),
            $"已导出到：\n{path}",
            "导出成功",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

    private void ShowExportError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "导出失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    private static bool IsExportException(Exception exception)
        => exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException or
            OverflowException;
}
