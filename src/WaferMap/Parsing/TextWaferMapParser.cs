using System.Globalization;
using System.Text.RegularExpressions;
using WaferMap.Models;

namespace WaferMap.Parsing;

public sealed class TextWaferMapParser
{
    private static readonly Regex HeaderRegex = new(
        @"^\s*(?<key>DEVICE|Lot No|WAFERID|FLAT ZONE|PASS|FAIL|X|Y|WaferMapToolRules)\s*:\s*(?<value>.*?)\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public WaferMapDocument Parse(string text)
    {
        WaferMapParseLimits.ValidateText(text);
        return RowDataWaferMapParser.CanParse(text)
            ? new RowDataWaferMapParser().Parse(text)
            : ParseClassic(text);
    }

    private WaferMapDocument ParseClassic(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var headers = new Dictionary<string, (string Value, int Line)>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < lines.Length; index++)
        {
            var match = HeaderRegex.Match(lines[index]);
            if (match.Success)
            {
                headers[match.Groups["key"].Value] = (match.Groups["value"].Value.Trim(), index + 1);
            }
        }

        if (!headers.TryGetValue("X", out var xHeader))
        {
            throw new WaferMapParseException("Missing X header.", null);
        }

        if (!headers.TryGetValue("Y", out var yHeader))
        {
            throw new WaferMapParseException("Missing Y header.", null);
        }

        if (!int.TryParse(xHeader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var columns) || columns <= 0)
        {
            throw new WaferMapParseException("X header must be a positive integer.", xHeader.Line);
        }

        if (!int.TryParse(yHeader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rows) || rows <= 0)
        {
            throw new WaferMapParseException("Y header must be a positive integer.", yHeader.Line);
        }

        WaferMapParseLimits.ValidateDimensions(columns, rows, Math.Max(xHeader.Line, yHeader.Line));

        var lastHeaderLine = headers.Values.Max(header => header.Line);
        var dataStart = lastHeaderLine;
        while (dataStart < lines.Length && string.IsNullOrWhiteSpace(lines[dataStart]))
        {
            dataStart++;
        }

        var matrixRows = new List<(string[] Cells, int Line)>(rows);
        var lineIndex = dataStart;
        while (lineIndex < lines.Length && matrixRows.Count < rows)
        {
            var trimmed = lines[lineIndex].Trim();
            if (trimmed.Length == 0)
            {
                lineIndex++;
                continue;
            }

            if (IsTrailingFooterFragment(trimmed))
            {
                break;
            }

            var row = Regex.Split(trimmed, @"\s+");
            if (row.Length != columns)
            {
                throw new WaferMapParseException(
                    $"Expected {columns} map cells but found {row.Length}.",
                    lineIndex + 1);
            }

            matrixRows.Add((row, lineIndex + 1));
            lineIndex++;
        }

        if (matrixRows.Count != rows)
        {
            throw new WaferMapParseException(
                $"Expected {rows} rows but found {matrixRows.Count} rows.",
                lineIndex < lines.Length ? lineIndex + 1 : null);
        }

        var extraRows = 0;
        var firstExtraLine = (int?)null;
        while (lineIndex < lines.Length)
        {
            var trimmed = lines[lineIndex].Trim();
            if (trimmed.Length == 0 || IsTrailingFooterFragment(trimmed))
            {
                lineIndex++;
                continue;
            }

            extraRows++;
            firstExtraLine ??= lineIndex + 1;
            lineIndex++;
        }

        if (extraRows > 0)
        {
            throw new WaferMapParseException(
                $"Expected {rows} rows but found {rows + extraRows} rows. Unexpected content after the matrix.",
                firstExtraLine);
        }

        var values = matrixRows.SelectMany(row => row.Cells.Select(symbol => (Symbol: symbol, row.Line))).ToArray();
        var symbolIds = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var symbols = new List<string>();
        var cellIds = new ushort[values.Length];

        for (var index = 0; index < values.Length; index++)
        {
            var symbol = values[index].Symbol;
            if (!symbolIds.TryGetValue(symbol, out var symbolId))
            {
                symbolId = WaferMapParseLimits.NextSymbolId(symbols.Count, values[index].Line);
                symbolIds.Add(symbol, symbolId);
                symbols.Add(symbol);
            }

            cellIds[index] = symbolId;
        }

        var metadata = new WaferMapMetadata(
            GetHeader(headers, "DEVICE"),
            GetHeader(headers, "Lot No"),
            GetHeader(headers, "WAFERID"),
            GetHeader(headers, "FLAT ZONE"),
            ParseNullableInt(GetHeader(headers, "PASS"), headers.GetValueOrDefault("PASS").Line, "PASS"),
            ParseNullableInt(GetHeader(headers, "FAIL"), headers.GetValueOrDefault("FAIL").Line, "FAIL"),
            columns,
            rows)
        {
            // 旧 Classic 文件无需扩展头；存在时交给会话沿用已有规则校验和覆盖流程。
            AdditionalHeaders = headers.TryGetValue("WaferMapToolRules", out var savedRules)
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["WaferMapToolRules"] = savedRules.Value
                }
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        };

        return new WaferMapDocument(metadata, symbols, cellIds, WaferMapFormat.Classic);
    }

    private static bool IsTrailingFooterFragment(string value)
        => string.Equals(value, "},", StringComparison.Ordinal) ||
           string.Equals(value, "}", StringComparison.Ordinal);

    private static string GetHeader(
        IReadOnlyDictionary<string, (string Value, int Line)> headers,
        string key)
        => headers.TryGetValue(key, out var header) ? header.Value : string.Empty;

    private static int? ParseNullableInt(string value, int lineNumber, string key)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
        {
            throw new WaferMapParseException($"{key} header must be an integer.", lineNumber);
        }

        return result;
    }
}
