using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using WaferMap.Models;
using WaferMap.Parsing;

namespace Main;

public partial class MainWindow
{
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
        {
            return;
        }

        _hostWindow = this;
        Closing += OnHostWindowClosing;

        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            await LoadFileWithPromptAsync(args[1]);
        }
    }

    public Task LoadFileAsync(string path) => LoadFileWithPromptAsync(path);

    private async Task LoadFileWithPromptAsync(string path)
    {
        if (IsBusy || _isPromptingLoad)
        {
            return;
        }

        _isPromptingLoad = true;
        try
        {
            if (!await ConfirmContinueWithUnsavedChangesAsync())
            {
                return;
            }

            await LoadFileCoreAsync(path);
        }
        finally
        {
            _isPromptingLoad = false;
        }
    }

    private async void OnOpenClick(object sender, RoutedEventArgs e)
        => await ShowOpenFileDialogAsync();

    private async Task ShowOpenFileDialogAsync()
    {
        if (IsBusy || _isPromptingLoad)
        {
            return;
        }

        _isPromptingLoad = true;
        try
        {
            if (!await ConfirmContinueWithUnsavedChangesAsync())
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Filter = "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            {
                await LoadFileCoreAsync(dialog.FileName);
            }
        }
        finally
        {
            _isPromptingLoad = false;
        }
    }

    private async Task LoadFileCoreAsync(string path)
    {
        if (IsBusy)
        {
            return;
        }

        _isLoading = true;
        IsEnabled = false;
        UpdateSaveState();
        try
        {
            try
            {
                await _session.LoadFileAsync(path);
            }
            catch (WaferMapParseException exception)
            {
                ShowFileError(exception.Message);
                return;
            }
            catch (IOException exception)
            {
                ShowFileError(exception.Message);
                return;
            }
            catch (UnauthorizedAccessException exception)
            {
                ShowFileError(exception.Message);
                return;
            }

            _useRecalculatedHeaderStatistics = false;
            MapControl.Document = _session.CurrentDocument;
            MapControl.Rules = _session.CurrentRules;
            MapControl.CategoryVisibility = _session.CategoryVisibility;
            MapControl.ActiveProfileName = _session.ActiveProfileName;
            MapControl.SelectedIndices = new HashSet<int>();
            MapControl.SearchMatches = new HashSet<int>();
            MapControl.HighlightedSymbol = null;
            _searchMatches = Array.Empty<int>();
            _currentSearchMatchIndex = -1;
            SearchBox.Clear();
            _session.SetSelection(Array.Empty<int>());
            UpdateBinEditState();
            SelectionStatusText.Text = "Selection: 0";

            BindSessionCollections();
            RefreshBinEditChoices();
            BindProfileControls();
            ApplyActiveDisplayOptions();
            EmptyStateText.Visibility = Visibility.Collapsed;
            UpdateSummary();
            UpdateSelectionStatisticsText();
            UpdateViewportStatus();
            UpdateSearchNavigationState();
            MapControl.RequestRender();
        }
        finally
        {
            IsEnabled = true;
            _isLoading = false;
            UpdateSaveState();
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!TryGetFirstTextFile(e.Data, out var path))
        {
            return;
        }

        e.Handled = true;
        await LoadFileWithPromptAsync(path);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = TryGetFirstTextFile(e.Data, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private static bool TryGetFirstTextFile(IDataObject data, out string path)
    {
        path = string.Empty;
        if (!data.GetDataPresent(DataFormats.FileDrop) ||
            data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return false;
        }

        path = files.FirstOrDefault(file =>
            string.Equals(Path.GetExtension(file), ".txt", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        return path.Length > 0;
    }

    private void ShowFileError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "打开文件失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    private void UpdateSaveState()
    {
        SaveMapButton.IsEnabled = !IsBusy && _session.CanSave;
        DirtyStateText.Text = _exportOperation.IsRunning
            ? "正在导出，请稍候…"
            : _session.CurrentDocument is null
            ? "未打开文件"
            : _session.IsDirty ? "已修改，未保存" : "已保存";
    }

    private async Task<bool> TrySaveMapAsync()
    {
        if (IsBusy || !_session.CanSave)
        {
            return false;
        }

        var originalName = _session.CurrentFilePath is null
            ? "wafermap_modified.txt"
            : Path.GetFileNameWithoutExtension(_session.CurrentFilePath) + "_modified.txt";
        var dialog = new SaveFileDialog
        {
            Filter = "WaferMap text (*.txt)|*.txt|All files (*.*)|*.*",
            FileName = originalName,
            AddExtension = true,
            DefaultExt = ".txt"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return false;
        }

        _isSaving = true;
        UpdateSaveState();
        IsEnabled = false;

        try
        {
            await _session.SaveModifiedAsync(dialog.FileName);
            if (_session.CurrentDocument?.Format == WaferMapFormat.Classic)
            {
                _useRecalculatedHeaderStatistics = true;
            }
        }
        catch (Exception exception) when (IsExportException(exception))
        {
            ShowSaveError(exception.Message);
            return false;
        }
        finally
        {
            IsEnabled = true;
            _isSaving = false;
            UpdateSaveState();
        }

        UpdateSummary();
        return true;
    }

    private async void OnSaveMapClick(object sender, RoutedEventArgs e)
        => await TrySaveMapAsync();

    private async Task<bool> ConfirmContinueWithUnsavedChangesAsync()
    {
        if (IsBusy)
        {
            return false;
        }

        if (!_session.IsDirty)
        {
            return true;
        }

        var result = MessageBox.Show(
            Window.GetWindow(this),
            "当前 WaferMap 已修改但尚未保存。是否先保存？",
            "未保存的修改",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        return result switch
        {
            MessageBoxResult.Yes => await TrySaveMapAsync(),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private async void OnHostWindowClosing(
        object? sender,
        System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        if (IsBusy)
        {
            e.Cancel = true;
            return;
        }

        if (!_session.IsDirty)
        {
            return;
        }

        e.Cancel = true;
        if (!await ConfirmContinueWithUnsavedChangesAsync())
        {
            return;
        }

        var hostWindow = _hostWindow;
        if (hostWindow is null)
        {
            return;
        }

        _allowClose = true;
        _ = hostWindow.Dispatcher.BeginInvoke(
            DispatcherPriority.Normal,
            new Action(hostWindow.Close));
    }

    private void ShowSaveError(string message)
        => MessageBox.Show(
            Window.GetWindow(this),
            message,
            "保存失败",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
}
