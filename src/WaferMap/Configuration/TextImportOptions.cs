using System.Text.Json;

namespace WaferMap.Configuration;

public enum TextImportMode { Auto, Custom }
public enum TextCellFormat { Characters, Whitespace, Delimited }
public enum TextDimensionPolicy { ActualMatrix, StrictHeader }
public enum TextHeaderField { Device, Lot, Wafer, Orientation, Columns, Rows, Pass, Fail, Dies }

public sealed class TextHeaderMapping
{
    public TextHeaderField Field { get; set; }
    public string Alias { get; set; } = "";
    public string Separator { get; set; } = ":";
    public string Prefix { get; set; } = "";
    public TextHeaderMapping Clone() => new() { Field = Field, Alias = Alias, Separator = Separator, Prefix = Prefix };
}

/// <summary>客户文本矩阵配置；字面标记用于确定边界，不执行脚本或任意表达式。</summary>
public sealed class TextImportOptions
{
    public static IReadOnlyList<string> PresetIds { get; } = Array.AsReadOnly(new[]
        { "classic", "rowdata", "prefixed-characters", "wafer-map", "crrc", "kpr", "mapping" });
    public TextImportMode Mode { get; set; } = TextImportMode.Auto;
    public string? PresetId { get; set; }
    public TextCellFormat CellFormat { get; set; } = TextCellFormat.Characters;
    public string Delimiter { get; set; } = ",";
    public List<string> RowPrefixes { get; set; } = new();
    public string? StartMarker { get; set; }
    public string? EndMarker { get; set; }
    public TextDimensionPolicy DimensionPolicy { get; set; } = TextDimensionPolicy.ActualMatrix;
    public string? EmptyFieldSymbol { get; set; }
    public List<TextHeaderMapping> HeaderMappings { get; set; } = new();

    public TextImportOptions Clone() => new()
    {
        Mode = Mode, PresetId = PresetId, CellFormat = CellFormat, Delimiter = Delimiter,
        RowPrefixes = RowPrefixes.ToList(), StartMarker = StartMarker, EndMarker = EndMarker,
        DimensionPolicy = DimensionPolicy, EmptyFieldSymbol = EmptyFieldSymbol,
        HeaderMappings = HeaderMappings.Select(item => item.Clone()).ToList()
    };

    public void Validate()
    {
        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(CellFormat) || !Enum.IsDefined(DimensionPolicy))
            throw new JsonException("文本解析模式或尺寸依据无效。");
        if (!string.IsNullOrEmpty(PresetId) && !PresetIds.Contains(PresetId, StringComparer.Ordinal))
            throw new JsonException($"未知解析预置：{PresetId}。");
        if (Delimiter is null || Delimiter.Contains('\r') || Delimiter.Contains('\n') || Delimiter.Contains('"')
            || CellFormat == TextCellFormat.Delimited && Delimiter.Length == 0)
            throw new JsonException("分隔符不能为空，也不能包含换行或引号。");
        if (RowPrefixes is null || HeaderMappings is null)
            throw new JsonException("解析前缀和元数据映射不能为 null。");
        var normalized = new List<string>();
        foreach (var prefix in RowPrefixes)
        {
            if (string.IsNullOrWhiteSpace(prefix) || prefix.Contains('\r') || prefix.Contains('\n'))
                throw new JsonException("数据行前缀不能为空或包含换行。");
            var value = NormalizePrefix(prefix);
            if (normalized.Any(existing => value.StartsWith(existing, StringComparison.OrdinalIgnoreCase)
                || existing.StartsWith(value, StringComparison.OrdinalIgnoreCase)))
                throw new JsonException("数据行前缀重复或互相覆盖。");
            normalized.Add(value);
        }
        if (StartMarker is not null && string.IsNullOrWhiteSpace(StartMarker)
            || EndMarker is not null && string.IsNullOrWhiteSpace(EndMarker)
            || StartMarker is not null && StartMarker.Equals(EndMarker, StringComparison.OrdinalIgnoreCase)
            || StartMarker?.IndexOfAny(new[] { '\r', '\n' }) >= 0 || EndMarker?.IndexOfAny(new[] { '\r', '\n' }) >= 0)
            throw new JsonException("起止标记不能为空、相同或包含换行。");
        if (EmptyFieldSymbol is not null && (string.IsNullOrWhiteSpace(EmptyFieldSymbol) || EmptyFieldSymbol.Any(char.IsWhiteSpace)))
            throw new JsonException("空字段映射必须为完整非空 Bin 符号。");
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in HeaderMappings)
        {
            if (item is null || !Enum.IsDefined(item.Field) || string.IsNullOrWhiteSpace(item.Alias)
                || string.IsNullOrEmpty(item.Separator) || item.Prefix is null
                || (item.Alias + item.Separator + item.Prefix).IndexOfAny(new[] { '\r', '\n' }) >= 0
                || !keys.Add(item.Prefix + "|" + item.Alias + "|" + item.Separator))
                throw new JsonException("元数据映射无效或重复。");
        }
    }

    // 冒号两侧空白没有客户语义，统一比较以防看似不同的前缀相互覆盖。
    internal static string NormalizePrefix(string value) => string.Join(":", value.Trim().Split(':').Select(part => part.Trim()));
}
