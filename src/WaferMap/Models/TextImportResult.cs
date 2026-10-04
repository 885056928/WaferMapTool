namespace WaferMap.Models;

/// <summary>解析的完整结果；试解析只展示此结果，不发布到当前地图。</summary>
public sealed record TextImportResult(
    WaferMapDocument Document,
    int FirstDataLine,
    int LastDataLine,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyList<BinRule> SourceRules);
