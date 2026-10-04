using WaferMap.Configuration;
using WaferMap.Models;

namespace WaferMap.Parsing;

/// <summary>文本地图统一入口：预置和自定义配置共享矩阵校验流程。</summary>
public sealed class TextWaferMapParser
{
    public WaferMapDocument Parse(string text) => Parse(text, new TextImportOptions(), Array.Empty<BinRule>()).Document;

    public TextImportResult Parse(string text, TextImportOptions options, IReadOnlyList<BinRule> configuredRules,
        CancellationToken cancellationToken = default)
    {
        WaferMapParseLimits.ValidateText(text);
        options.Validate();
        if (options.Mode == TextImportMode.Custom)
            return TextMatrixReader.Read(text, options.Clone(), configuredRules, cancellationToken);
        var candidates = options.PresetId is { Length: > 0 } id
            ? new[] { TextImportPresets.Get(id) } : TextImportPresets.Match(text);
        var results = new List<TextImportResult>();
        WaferMapParseException? firstError = null;
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            candidate.DimensionPolicy = options.DimensionPolicy;
            try
            {
                results.Add(TextMatrixReader.Read(text, candidate, configuredRules, cancellationToken,
                    candidate.PresetId is { } preset ? TextImportPresets.Definition(preset) : null));
            }
            catch (WaferMapParseException error) { firstError ??= error; }
        }
        if (results.Count == 0) throw firstError ?? new WaferMapParseException("无法匹配文本矩阵，请选择或配置解析方案。");
        var result = results[0];
        if (results.Skip(1).Any(other => !SameMatrix(result.Document, other.Document)))
            throw new WaferMapParseException("Ambiguous import templates; choose a preset or configure the cell format.");
        return result;
    }

    private static bool SameMatrix(WaferMapDocument left, WaferMapDocument right)
    {
        if (left.Width != right.Width || left.Height != right.Height) return false;
        for (var i = 0; i < left.CellCount; i++)
            if (left.Symbols[left.CellSymbolIds.Span[i]] != right.Symbols[right.CellSymbolIds.Span[i]]) return false;
        return true;
    }
}
