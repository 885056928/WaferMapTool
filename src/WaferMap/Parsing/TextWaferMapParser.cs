using System.Globalization;
using System.Text.RegularExpressions;
using WaferMap.Models;

namespace WaferMap.Parsing;

public sealed class TextWaferMapParser
{
    private static readonly Regex HeaderRegex = new(
        @"^\s*(?<key>DEVICE|Lot No|WAFERID|FLAT ZONE|PASS|FAIL|X|Y)\s*:\s*(?<value>.*?)\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public WaferMapDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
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

        var values = new List<(string Symbol, int Line)>(columns * rows);
        var dataStart = Math.Max(xHeader.Line, yHeader.Line);

        for (var lineIndex = dataStart; lineIndex < lines.Length && values.Count < columns * rows; lineIndex++)
        {
            var line = lines[lineIndex];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var row = Regex.Split(line.Trim(), @"\s+");
            if (row.Length != columns)
            {
                throw new WaferMapParseException(
                    $"Expected {columns} map cells but found {row.Length}.",
                    lineIndex + 1);
            }

            foreach (var symbol in row)
            {
                values.Add((symbol, lineIndex + 1));
            }
        }

        if (values.Count != columns * rows)
        {
            throw new WaferMapParseException(
                $"Expected {rows} rows and {columns * rows} cells but found {values.Count} cells.",
                null);
        }

        var symbolIds = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var symbols = new List<string>();
        var cellIds = new ushort[values.Count];

        for (var index = 0; index < values.Count; index++)
        {
            var symbol = values[index].Symbol;
            if (!symbolIds.TryGetValue(symbol, out var symbolId))
            {
                symbolId = checked((ushort)symbols.Count);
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
            rows);

        return new WaferMapDocument(metadata, symbols, cellIds);
    }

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