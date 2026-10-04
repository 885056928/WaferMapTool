using System.Text.RegularExpressions;
using WaferMap.Configuration;
using WaferMap.Models;

namespace WaferMap.Parsing;

/// <summary>预置只描述文本结构和初始语义，矩阵读取始终由同一流程执行。</summary>
public static class TextImportPresets
{
    private sealed record Preset(TextImportDefinition Definition, string[] RequiredPatterns, string[] ForbiddenPatterns);
    private static readonly BinRule[] SeparatedRules =
    {
        Rule("___", BinCategory.NoDie), Rule(".", BinCategory.NoDie), Rule("001", BinCategory.Pass),
        new() { Symbol = "$$$", Category = BinCategory.Custom, DisplayName = "已挑芯片", ColorHex = "#FBC02D", ExcludeFromYield = true, IsConfirmed = true }
    };
    private static readonly BinRule[] CharacterRules = { Rule(".", BinCategory.NoDie) };
    private static readonly List<TextHeaderMapping> Mappings = CreateMappings();
    private static readonly Preset[] Presets =
    {
        Make("classic", TextCellFormat.Whitespace, new[] { @"^\s*X\s*:", @"^\s*Y\s*:" }, Array.Empty<string>(), required: new[] { TextHeaderField.Columns, TextHeaderField.Rows }, rules: new[] { Rule(".", BinCategory.NoDie), Rule("$", BinCategory.Pass) }, footers: new[] { "}", "}," }, maxFooters: 2),
        Make("rowdata", TextCellFormat.Whitespace, new[] { @"^\s*RowData\s*:" }, new[] { @"^\s*Column Count\s*:", @"^\s*BCEQU\s*:\s*00\s*$[\s\S]*?^\s*RowData\s*:\s*\S*\.\S*\s*$" }, prefixes: new[] { "RowData:" }, required: new[] { TextHeaderField.Columns, TextHeaderField.Rows }, rules: SeparatedRules),
        Make("prefixed-characters", TextCellFormat.Characters, new[] { @"^\s*(?:Row Data\s*:|BCEQU\s*:\s*00\s*$[\s\S]*?^\s*RowData\s*:\s*\S*\.\S*\s*$)" }, Array.Empty<string>(), prefixes: new[] { "RowData:", "Row Data:" }, rules: CharacterRules),
        Make("wafer-map", TextCellFormat.Characters, new[] { @"^\s*WAFER_MAP\s*=\s*\{" }, Array.Empty<string>(), start: "MAP = {", end: "}", preambles: new[] { "WAFER_MAP = {" }, footers: new[] { "}" }, minFooters: 1, maxFooters: 1, required: new[] { TextHeaderField.Columns, TextHeaderField.Rows }, rules: CharacterRules),
        Make("crrc", TextCellFormat.Characters, new[] { @"^\s*Empty\s*$", @"^\s*CRC\s*$" }, Array.Empty<string>(), start: "Empty", end: "CRC", rules: CharacterRules),
        Make("kpr", TextCellFormat.Characters, new[] { @"^\s*Device Name\s*:", @"^\s*Wafer ID\s*:", @"^\s*Flat/Notch\s*:" }, new[] { @"^\s*X\s*:", @"^\s*Row\s*Data\s*:" }, footers: new[] { "}", "}," }, maxFooters: 2, rules: CharacterRules),
        Make("mapping", TextCellFormat.Characters, new[] { @"^\s*//\s*Row Count\s*:", @"^\s*//\s*Column Count\s*:" }, Array.Empty<string>())
    };

    public static IReadOnlyList<TextImportOptions> Match(string text)
    {
        WaferMapParseLimits.ValidateText(text);
        var matches = Presets.Where(preset => preset.RequiredPatterns.All(pattern => IsMatch(text, pattern))
            && !preset.ForbiddenPatterns.Any(pattern => IsMatch(text, pattern))).Select(preset => preset.Definition.Options.Clone()).ToList();
        if (matches.Count > 0) return matches;
        // 无结构标记时不猜业务分类；多个分词候选由完整矩阵校验后决定，歧义必须交给用户。
        return new[] { TextCellFormat.Characters, TextCellFormat.Whitespace, TextCellFormat.Delimited }
            .Select(format => new TextImportOptions { CellFormat = format, HeaderMappings = Mappings.Select(item => item.Clone()).ToList() }).ToArray();
    }

    public static TextImportOptions Get(string id) => Definition(id).Options.Clone();
    internal static TextImportDefinition Definition(string id)
        => Presets.FirstOrDefault(preset => preset.Definition.Options.PresetId == id)?.Definition
            ?? throw new WaferMapParseException($"未知解析预置：{id}。");
    private static bool IsMatch(string text, string pattern)
        => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
    private static BinRule Rule(string symbol, BinCategory category)
        => new() { Symbol = symbol, Category = category, DisplayName = category.ToString(), ColorHex = category == BinCategory.NoDie ? "#607D8B" : "#55B96A", IsConfirmed = true };
    private static Preset Make(string id, TextCellFormat format, string[] patterns, string[] forbidden,
        string[]? prefixes = null, string? start = null, string? end = null, string[]? preambles = null,
        string[]? footers = null, int minFooters = 0, int maxFooters = 0, TextHeaderField[]? required = null, BinRule[]? rules = null)
    {
        var options = new TextImportOptions { PresetId = id, CellFormat = format, RowPrefixes = prefixes?.ToList() ?? new(),
            StartMarker = start, EndMarker = end, HeaderMappings = Mappings.Select(item => item.Clone()).ToList() };
        return new(new(options, preambles ?? Array.Empty<string>(), footers ?? Array.Empty<string>(), minFooters, maxFooters,
            required ?? Array.Empty<TextHeaderField>(), rules ?? Array.Empty<BinRule>()), patterns, forbidden);
    }
    private static List<TextHeaderMapping> CreateMappings()
    {
        var result = new List<TextHeaderMapping>();
        Add(TextHeaderField.Device, "DEVICE", "Device Name");
        Add(TextHeaderField.Lot, "LOT", "Lot No", "Lot Number", "Lot ID", "Wafer Lot#");
        Add(TextHeaderField.Wafer, "WAFER", "WAFERID", "Wafer ID");
        Add(TextHeaderField.Orientation, "FNLOC", "FLAT ZONE", "Wafer Flat", "Flat/Notch", "Flat_Notch Direction", "Original/Current Notch Direction");
        Add(TextHeaderField.Columns, "COLCT", "X", "Column Count", "Column", "COLUMNS");
        Add(TextHeaderField.Rows, "ROWCT", "Y", "Row Count", "Row", "ROWS");
        Add(TextHeaderField.Pass, "PASS", "Total Pass", "Pass Die");
        Add(TextHeaderField.Fail, "FAIL", "Total Fail");
        Add(TextHeaderField.Dies, "DIES", "ACTUAL_DIES", "Total Die", "Total Tested", "Gross Die");
        return result;
        void Add(TextHeaderField field, params string[] aliases)
        {
            foreach (var alias in aliases.Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (var separator in new[] { ":", "=" })
            foreach (var prefix in new[] { "", "//" })
                result.Add(new() { Field = field, Alias = alias, Separator = separator, Prefix = prefix });
        }
    }
}
