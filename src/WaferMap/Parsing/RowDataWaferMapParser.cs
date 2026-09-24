using System.Globalization;
using System.Text.RegularExpressions;
using WaferMap.Models;

namespace WaferMap.Parsing;

public sealed class RowDataWaferMapParser
{
    private static readonly Regex HeaderRegex = new(
        @"^\s*(?<key>[A-Za-z][A-Za-z0-9]*)\s*:\s*(?<value>.*?)\s*$",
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
            var key = match.Groups["key"].Value;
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

        for (var index = 0; index < lines.Length; index++)
        {
            var match = HeaderRegex.Match(lines[index]);
            if (!match.Success || match.Groups["key"].Value.Equals("RowData", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            headers[match.Groups["key"].Value] = (match.Groups["value"].Value.Trim(), index + 1);
        }

        var columns = ParseRequiredPositiveInt(headers, "COLCT");
        var rows = ParseRequiredPositiveInt(headers, "ROWCT");
        var cellCount = WaferMapParseLimits.ValidateDimensions(
            columns, rows, Math.Max(headers["COLCT"].Line, headers["ROWCT"].Line));
        var matrixRows = new List<(string[] Cells, int Line)>(rows);

        for (var index = 0; index < lines.Length; index++)
        {
            var match = HeaderRegex.Match(lines[index]);
            if (!match.Success || !match.Groups["key"].Value.Equals("RowData", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = match.Groups["value"].Value.Trim();
            var row = value.Length == 0 ? Array.Empty<string>() : Regex.Split(value, @"\s+");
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

    private static string GetHeader(
        IReadOnlyDictionary<string, (string Value, int Line)> headers,
        string key)
        => headers.TryGetValue(key, out var header) ? header.Value : string.Empty;
}
