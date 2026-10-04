using System.IO;
using System.Text.Json;
using System.ComponentModel;
using Main.Infrastructure;
using Main.Services;
using WaferMap.Abstractions;
using WaferMap.Configuration;
using WaferMap.Models;
using WaferMap.Parsing;
using ObservableObject = Main.Infrastructure.ObservableObject;

namespace Main.ViewModels;

/// <summary>文本解析草稿及试解析结果；不会替换正在显示的地图。</summary>
internal sealed class TextImportViewModel : ObservableObject, IDisposable
{
    #region 属性
    private readonly IWaferMapSession _session;
    private readonly OperationState _state;
    private readonly IUserDialogService _dialogs;
    private readonly Func<bool> _commit;
    private TextImportOptions _draft = new();
    private CancellationTokenSource? _cancellation;
    private int _version;
    private bool _refreshing, _disposed, _isPreviewStale;
    private string _rowPrefixesText = "", _metadataMappingsText = "", _validationMessage = "", _previewSummary = "选择样例试解析，不会替换当前地图。";
    private static readonly string[] FieldNames = { "设备", "批次", "晶圆号", "方向", "列数", "行数", "良品数", "不良数", "芯片数" };
    public TextImportOptions Draft => _draft.Clone();
    public IReadOnlyList<string> ModeChoices { get; } = new[] { "自动识别", "自定义配置" };
    public IReadOnlyList<string> FormatChoices { get; } = new[] { "单字符矩阵", "空白分隔（完整 Bin）", "指定分隔符 / CSV" };
    public IReadOnlyList<string> DimensionChoices { get; } = new[] { "以实际矩阵为准", "与文件头严格一致" };
    public IReadOnlyList<string> PresetChoices { get; } = new[] { "自动选择", "Classic 分隔矩阵", "RowData 分隔矩阵", "带前缀单字符", "WAFER_MAP 区域", "CRRC Empty/CRC", "KPR 裸矩阵", "mapping 数字矩阵" };
    private static readonly string?[] PresetIds = new string?[] { null }.Concat(TextImportOptions.PresetIds).ToArray();
    public bool CanConfigure => !_disposed && _state.Kind is OperationKind.Idle or OperationKind.Confirming;
    public int ModeIndex { get => (int)_draft.Mode; set { if (value >= 0 && value != ModeIndex) { _draft.Mode = (TextImportMode)value; Changed(nameof(ModeIndex)); } } }
    public int FormatIndex { get => (int)_draft.CellFormat; set { if (value >= 0 && value != FormatIndex) { _draft.CellFormat = (TextCellFormat)value; Changed(nameof(FormatIndex)); } } }
    public int DimensionIndex { get => (int)_draft.DimensionPolicy; set { if (value >= 0 && value != DimensionIndex) { _draft.DimensionPolicy = (TextDimensionPolicy)value; Changed(nameof(DimensionIndex)); } } }
    public int PresetIndex
    {
        get => Math.Max(0, Array.IndexOf(PresetIds, _draft.PresetId));
        set
        {
            if (_refreshing || value < 0 || value >= PresetIds.Length || value == PresetIndex) return;
            var mode = _draft.Mode; var dimensions = _draft.DimensionPolicy;
            _draft = PresetIds[value] is { } id ? TextImportPresets.Get(id) : new TextImportOptions();
            _draft.Mode = mode; _draft.DimensionPolicy = dimensions;
            FillText(); NotifyFields(); Changed(nameof(PresetIndex));
        }
    }
    public string Delimiter { get => _draft.Delimiter; set { if (value != Delimiter) { _draft.Delimiter = value; Changed(nameof(Delimiter)); } } }
    public string StartMarker { get => _draft.StartMarker ?? ""; set { if (value != StartMarker) { _draft.StartMarker = NullIfEmpty(value); Changed(nameof(StartMarker)); } } }
    public string EndMarker { get => _draft.EndMarker ?? ""; set { if (value != EndMarker) { _draft.EndMarker = NullIfEmpty(value); Changed(nameof(EndMarker)); } } }
    public string EmptyFieldSymbol { get => _draft.EmptyFieldSymbol ?? ""; set { if (value != EmptyFieldSymbol) { _draft.EmptyFieldSymbol = NullIfEmpty(value); Changed(nameof(EmptyFieldSymbol)); } } }
    public string RowPrefixesText { get => _rowPrefixesText; set { if (SetProperty(ref _rowPrefixesText, value)) Changed(nameof(RowPrefixesText)); } }
    public string MetadataMappingsText { get => _metadataMappingsText; set { if (SetProperty(ref _metadataMappingsText, value)) Changed(nameof(MetadataMappingsText)); } }
    public string ValidationMessage { get => _validationMessage; private set => SetProperty(ref _validationMessage, value); }
    public string PreviewSummary { get => _previewSummary; private set => SetProperty(ref _previewSummary, value); }
    public bool IsPreviewStale { get => _isPreviewStale; private set => SetProperty(ref _isPreviewStale, value); }
    #endregion

    #region 命令
    public AsyncRelayCommand PreviewCommand { get; }
    public RelayCommand CancelPreviewCommand { get; }
    #endregion

    #region 方法
    public TextImportViewModel(IWaferMapSession session, OperationState state, IUserDialogService dialogs, Func<bool> commit)
    {
        _session = session; _state = state; _dialogs = dialogs; _commit = commit;
        PreviewCommand = new(PreviewAsync, () => !_disposed && _state.IsIdle, error => ValidationMessage = error.Message);
        CancelPreviewCommand = new(() => _cancellation?.Cancel(), () => _cancellation is not null);
        _state.PropertyChanged += OnStateChanged;
        RefreshFromProfile();
    }
    public void RefreshFromProfile()
    {
        _refreshing = true;
        try { _draft = _session.ActiveTextImportOptions; FillText(); NotifyFields(); }
        finally { _refreshing = false; }
        Changed(nameof(Draft));
    }
    private void FillText()
    {
        _rowPrefixesText = string.Join(Environment.NewLine, _draft.RowPrefixes);
        _metadataMappingsText = string.Join(Environment.NewLine, _draft.HeaderMappings.Select(item => $"{FieldNames[(int)item.Field]}|{item.Alias}|{item.Separator}|{item.Prefix}"));
    }
    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private TextImportOptions BuildOptions()
    {
        var result = _draft.Clone();
        result.RowPrefixes = RowPrefixesText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(value => value.Trim()).Where(value => value.Length > 0).ToList();
        result.HeaderMappings.Clear();
        foreach (var line in MetadataMappingsText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('|');
            var field = parts.Length > 0 ? Array.IndexOf(FieldNames, parts[0].Trim()) : -1;
            if (parts.Length != 4 || field < 0) throw new JsonException("元数据映射每行填写：字段|别名|分隔符|头前缀。字段可为设备、批次、晶圆号、方向、列数、行数、良品数、不良数、芯片数。");
            result.HeaderMappings.Add(new() { Field = (TextHeaderField)field, Alias = parts[1].Trim(), Separator = parts[2].Trim(), Prefix = parts[3].Trim() });
        }
        result.Validate();
        return result;
    }
    public bool CommitOptions()
    {
        try
        {
            var options = BuildOptions();
            if (options.Mode == TextImportMode.Custom && _session.RuleRows.Count == 0) throw new JsonException("自定义解析前请在符号规则页新增允许的 Bin。");
            _session.UpdateActiveTextImportOptions(options); _draft = options; ValidationMessage = ""; return true;
        }
        catch (JsonException error) { ValidationMessage = error.Message; return false; }
    }
    private async Task PreviewAsync()
    {
        if (!_commit()) return;
        var path = _dialogs.ChooseFile(FilePurpose.OpenMap); if (path is null) return;
        using var lease = _state.TryEnter(OperationKind.Loading); if (lease is null) return;
        var version = _version;
        using var cancellation = new CancellationTokenSource(); _cancellation = cancellation;
        CancelPreviewCommand.NotifyCanExecuteChanged(); ValidationMessage = ""; PreviewSummary = "正在试解析…"; IsPreviewStale = true;
        try
        {
            var options = BuildOptions();
            var rules = _session.ActiveConfiguredBinRules;
            var result = await _session.PreviewFileAsync(path, options, rules, cancellation.Token);
            // 用户修改了配置或已关闭面板时，旧计算结果不能被当作当前有效结果。
            if (_disposed || cancellation.IsCancellationRequested || version != _version) return;
            var counts = result.Document.CellSymbolIds.ToArray().GroupBy(id => result.Document.Symbols[id]).OrderBy(group => group.Key)
                .Select(group => $"{group.Key}：{group.Count()}");
            PreviewSummary = $"{Path.GetFileName(path)}\\n{result.Document.Width} 列 × {result.Document.Height} 行\\n数据源行：{result.FirstDataLine}～{result.LastDataLine}\\nBin：{string.Join("，", counts)}\\n{string.Join(Environment.NewLine, result.Diagnostics)}".Replace("\\n", Environment.NewLine);
            IsPreviewStale = false;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { if (!_disposed) PreviewSummary = "试解析已取消。"; }
        catch (Exception error) when (error is WaferMapParseException or JsonException or IOException or UnauthorizedAccessException)
        {
            if (!_disposed && version == _version)
            { ValidationMessage = error is WaferMapParseException { LineNumber: { } line } ? $"源文件第 {line} 行：{error.Message}" : error.Message; PreviewSummary = "试解析失败，请检查配置和样例。"; }
        }
        finally
        {
            _cancellation = null;
            if (!_disposed && IsPreviewStale && PreviewSummary == "正在试解析…") PreviewSummary = "配置已改变，结果已过期，请重新试解析。";
            CancelPreviewCommand.NotifyCanExecuteChanged();
        }
    }
    private void Changed(string property)
    {
        RaisePropertyChanged(property);
        if (_refreshing) return;
        _version++; IsPreviewStale = true; ValidationMessage = "";
    }
    public void InvalidatePreview() { _version++; IsPreviewStale = true; }
    private void NotifyFields()
    {
        foreach (var name in new[] { nameof(ModeIndex), nameof(FormatIndex), nameof(DimensionIndex), nameof(PresetIndex), nameof(Delimiter), nameof(StartMarker), nameof(EndMarker), nameof(EmptyFieldSymbol), nameof(RowPrefixesText), nameof(MetadataMappingsText) }) RaisePropertyChanged(name);
    }
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    { RaisePropertyChanged(nameof(CanConfigure)); PreviewCommand.NotifyCanExecuteChanged(); }
    public void Dispose()
    {
        _disposed = true; _cancellation?.Cancel(); _state.PropertyChanged -= OnStateChanged;
        PreviewCommand.NotifyCanExecuteChanged(); CancelPreviewCommand.NotifyCanExecuteChanged();
    }
    #endregion
}
