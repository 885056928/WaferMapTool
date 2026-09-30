using System.Globalization;
using System.Text.RegularExpressions;
using WaferMap.Models;

namespace WaferMap.Parsing;

public sealed class RowDataWaferMapParser
{
    private static readonly Regex HeaderRegex = new(
        @"^\s*(?<key>[A-Za-z][A-Za-z0-9 ]*)\s*:\s*(?<value>.*?)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool CanParse(string text)
    {
        WaferMapParseLimits.ValidateText(text);
        // Use the same header grammar as Parse, including whitespace before ':'.
        using var reader = new System.IO.StringReader(text);
        var hasRows = false;
        var hasColumns = false;
        var hasData = false;
        while (reader.ReadLine() is { } line)
        {
            var match = HeaderRegex.Match(line);
            if (!match.Success) continue;
            var key = NormalizeKey(match.Groups["key"].Value);
            hasRows |= key.Equals("ROWCT", StringComparison.OrdinalIgnoreCase);
            hasColumns |= key.Equals("COLCT", StringComparison.OrdinalIgnoreCase);
            hasData |= key.Equals("RowData", StringComparison.OrdinalIgnoreCase);
            if (hasRows && hasColumns && hasData) return true;
        }

        return false;
    }

    public WaferMapDocument Parse(string text)
    {
        WaferMapParseLimits.ValidateText(text);

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var headers = new Dictionary<string, (string Value, int Line)>(StringComparer.OrdinalIgnoreCase);
        var namedCharacterFormat = false;

        for (var index = 0; index < lines.Length; index++)
        {
            var match = HeaderRegex.Match(lines[index]);
            if (!match.Success) continue;
            var rawKey = match.Groups["key"].Value.Trim();
            var key = NormalizeKey(rawKey);
            namedCharacterFormat |= rawKey.Equals("Column Count", StringComparison.OrdinalIgnoreCase);
            if (key.Equals("RowData", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = match.Groups["value"].Value.Trim();
            if (key.Equals("BinInformation", StringComparison.OrdinalIgnoreCase))
            {
                var parts = value.Split(',').Select(part => part.Trim()).ToArray();
                if (parts.Length != 3 || parts[0].Length != 1
                    || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out _)
                    || !(parts[2].Equals("PASS", StringComparison.OrdinalIgnoreCase)
                        || parts[2].Equals("FAIL", StringComparison.OrdinalIgnoreCase)))
                    throw new WaferMapParseException("Invalid BinInformation definition.", index + 1);
                key += parts[0];
                value = parts[2].ToUpperInvariant();
                if (headers.TryGetValue(key, out var previous) && previous.Value != value)
                    throw new WaferMapParseException("Conflicting BinInformation definition.", index + 1);
            }
            headers[key] = (value, index + 1);
        }

        var columns = ParseRequiredPositiveInt(headers, "COLCT");
        var rows = ParseRequiredPositiveInt(headers, "ROWCT");
        var cellCount = WaferMapParseLimits.ValidateDimensions(
            columns, rows, Math.Max(headers["COLCT"].Line, headers["ROWCT"].Line));
        var matrixRows = new List<(string[] Cells, int Line)>(rows);

        // 兼容 BCEQU:00 的点阵文本样本；仅在所有数据行均为连续字符且存在空位点时启用。
        // 普通分隔格式（包括单列 001）仍按完整 Bin 字段解析并严格校验文件头。
        var dataValues = lines.Select(line => HeaderRegex.Match(line))
            .Where(match => match.Success && NormalizeKey(match.Groups["key"].Value).Equals("RowData", StringComparison.OrdinalIgnoreCase))
            .Select(match => match.Groups["value"].Value.Trim()).ToArray();
        var compact = GetHeader(headers, "BCEQU") == "00"
            && dataValues.Length > 0
            && dataValues.Any(value => value.Contains('.'))
            && dataValues.All(value => value.Length > 0 && !value.Any(char.IsWhiteSpace));
        var declaredColumns = columns;
        var declaredRows = rows;
        if (compact)
        {
            columns = dataValues[0].Length;
            rows = dataValues.Length;
            cellCount = WaferMapParseLimits.ValidateDimensions(columns, rows, headers["ROWCT"].Line);
        }

        for (var index = 0; index < lines.Length; index++)
        {
            var match = HeaderRegex.Match(lines[index]);
            if (!match.Success || !NormalizeKey(match.Groups["key"].Value).Equals("RowData", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = match.Groups["value"].Value.Trim();
            var row = compact || namedCharacterFormat ? value.Select(character => character.ToString()).ToArray()
                : value.Length == 0 ? Array.Empty<string>() : Regex.Split(value, @"\s+");
            if (row.Length != columns)
            {
                throw new WaferMapParseException(
                    $"Expected {columns} map cells but found {row.Length}.",
                    index + 1);
            }

            matrixRows.Add((row, index + 1));
            if (matrixRows.Count > rows)
            {
                throw new WaferMapParseException(
                    $"Expected {rows} rows but found more than {rows}.",
                    index + 1);
            }
        }

        if (matrixRows.Count != rows)
        {
            throw new WaferMapParseException(
                $"Expected {rows} rows but found {matrixRows.Count} rows.",
                null);
        }

        var symbolIds = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var symbols = new List<string>();
        var cellIds = new ushort[cellCount];
        var cellIndex = 0;

        foreach (var row in matrixRows)
        {
            foreach (var symbol in row.Cells)
            {
                if (!symbolIds.TryGetValue(symbol, out var symbolId))
                {
                    symbolId = WaferMapParseLimits.NextSymbolId(symbols.Count, row.Line);
                    symbolIds.Add(symbol, symbolId);
                    symbols.Add(symbol);
                }

                cellIds[cellIndex++] = symbolId;
            }
        }

        var knownHeaders = new HashSet<string>(
            new[] { "ROWCT", "COLCT", "DEVICE", "LOT", "WAFER", "FNLOC" },
            StringComparer.OrdinalIgnoreCase);
        var additionalHeaders = headers
            .Where(pair => !knownHeaders.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value.Value, StringComparer.OrdinalIgnoreCase);

        if (compact && (declaredColumns != columns || declaredRows != rows))
        {
            additionalHeaders["SourceDeclaredDimensions"] = $"{declaredColumns} x {declaredRows}";
            additionalHeaders["ImportWarning"] =
                $"文件头声明 {declaredColumns} 列、{declaredRows} 行，实际为 {columns} 列、{rows} 行；已按 BCEQU:00 连续字符兼容规则使用实际矩阵尺寸。";
        }

        var metadata = new WaferMapMetadata(
            GetHeader(headers, "DEVICE"),
            GetHeader(headers, "LOT"),
            GetHeader(headers, "WAFER"),
            GetHeader(headers, "FNLOC"),
            HeaderPass: null,
            HeaderFail: null,
            columns,
            rows)
        {
            AdditionalHeaders = additionalHeaders
        };

        return new WaferMapDocument(metadata, symbols, cellIds, WaferMapFormat.RowData);
    }

    private static int ParseRequiredPositiveInt(
        IReadOnlyDictionary<string, (string Value, int Line)> headers,
        string key)
    {
        if (!headers.TryGetValue(key, out var header) ||
            !int.TryParse(header.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ||
            value <= 0)
        {
            throw new WaferMapParseException($"{key} header must be a positive integer.", header.Line);
        }

        return value;
    }

    // 同一格式的客户头字段别名；保留行号，不重写整个源文本。
    private static string NormalizeKey(string key) => key.Trim().ToUpperInvariant() switch
    {
        "COLUMN COUNT" => "COLCT",
        "ROW COUNT" => "ROWCT",
        "ROW DATA" => "RowData",
        "DEVICE NAME" => "DEVICE",
        "LOT NUMBER" => "LOT",
        "WAFER ID" => "WAFER",
        "WAFER FLAT" => "FNLOC",
        _ => key.Trim()
    };

    private static string GetHeader(
        IReadOnlyDictionary<string, (string Value, int Line)> headers,
        string key)
        => headers.TryGetValue(key, out var header) ? header.Value : string.Empty;
}
