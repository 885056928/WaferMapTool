using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using WaferMap.Models;
using WaferMap.Rules;
using WaferMap.Services;

namespace WaferMap.Views;

public partial class PrintPreviewWindow : Window
{
    private static readonly PaperSizeOption[] PaperSizes =
    {
        new("A4", new PageMediaSize(PageMediaSizeName.ISOA4, 793.7008, 1122.5197)),
        new("A3", new PageMediaSize(PageMediaSizeName.ISOA3, 1122.5197, 1587.4016)),
        new("Letter", new PageMediaSize(PageMediaSizeName.NorthAmericaLetter, 816, 1056)),
        new("Legal", new PageMediaSize(PageMediaSizeName.NorthAmericaLegal, 816, 1344))
    };

    private readonly WaferMapDocument? _document;
    private readonly BinRuleSet? _rules;
    private readonly RotationAngle _rotation;
    private FixedDocument? _previewDocument;
    private bool _isInitialized;

    public PrintPreviewWindow()
    {
        InitializeComponent();
    }

    private PrintPreviewWindow(
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation)
        : this()
    {
        _document = document;
        _rules = rules;
        _rotation = rotation;

        PaperSizeComboBox.ItemsSource = PaperSizes;
        PaperSizeComboBox.SelectedIndex = 0;
        OrientationComboBox.SelectedIndex = 0;
        _isInitialized = true;
        RebuildPreview();
    }

    public static void ShowFor(
        WaferMapDocument document,
        BinRuleSet rules,
        RotationAngle rotation,
        Window? owner)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);

        var window = new PrintPreviewWindow(document, rules, rotation);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.Show();
    }

    private void OnPreviewOptionsChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitialized || _document is null || _rules is null)
        {
            return;
        }

        RebuildPreview();
    }

    private void RebuildPreview()
    {
        if (PaperSizeComboBox.SelectedItem is not PaperSizeOption paperSize ||
            _document is not { } document ||
            _rules is not { } rules)
        {
            return;
        }

        var landscape = OrientationComboBox.SelectedIndex == 1;
        try
        {
            _previewDocument = WaferPrintService.CreateDocument(
                document,
                rules,
                _rotation,
                paperSize.Size,
                landscape);
            PreviewViewer.Document = _previewDocument;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or OverflowException)
        {
            MessageBox.Show(
                this,
                $"无法生成打印预览：\n{exception.Message}",
                "打印预览失败",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (_previewDocument is null)
        {
            return;
        }

        try
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            dialog.PrintDocument(_previewDocument.DocumentPaginator, "Wafer Map");
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"打印未完成：\n{exception.Message}",
                "打印失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private sealed record PaperSizeOption(string Name, PageMediaSize Size)
    {
        public override string ToString() => Name;
    }
}
