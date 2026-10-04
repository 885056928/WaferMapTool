using System.Text.Json;
using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using WaferMap.Configuration;
using WaferMap.Models;

namespace WaferMap.Parsing;

/// <summary>所有客户共用的矩阵读取流程，只有配置数据决定边界、分词和头字段含义。</summary>
internal static class TextMatrixReader
{
    private static readonly Regex Header = new(@"^(?<key>[\p{L}][\p{L}\p{N} ._/#-]*?)\s*[:=]\s*(?<value>.*)$", RegexOptions.CultureInvariant);
    internal static TextImportResult Read(string text, TextImportOptions options, IReadOnlyList<BinRule> configuredRules,
        CancellationToken cancellationToken, TextImportDefinition? definition = null)
    {
        WaferMapParseLimits.ValidateText(text);
        options.Validate();
        var lines = new List<string>();
        using (var reader = new StringReader(text))
            while (reader.ReadLine() is { } line) lines.Add(line);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var mapped = new Dictionary<TextHeaderField, (string Value, int Line)>();
        var rows = new List<(string[] Cells, int Line)>();
        var allowed = configuredRules.Select(rule => rule.Symbol).ToHashSet(StringComparer.Ordinal);
        var strictSymbols = options.Mode == TextImportMode.Custom;
        if (strictSymbols && allowed.Count == 0) throw new WaferMapParseException("请先配置允许读取的 Bin 符号。");
        if (options.EmptyFieldSymbol is { } empty && !configuredRules.Any(rule => rule.Symbol == empty && rule.Category == BinCategory.NoDie))
            throw new WaferMapParseException("空字段映射必须指向配置中的 NoDie 符号。");
        var started = options.StartMarker is null;
        var ended = false;
        var headersClosed = false;
        var gapLine = 0;
        var footerCount = 0;
        var width = 0;
        for (var index = 0; index < lines.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var value = lines[index].Trim();
            var lineNumber = index + 1;
            if (ended)
            {
                if (value.Length == 0 || definition is null && options.EndMarker is not null) continue;
                if (definition is not null && definition.FooterMarkers.Any(marker => SameMarker(value, marker)) && footerCount < definition.MaxFooters)
                { footerCount++; continue; }
                throw new WaferMapParseException("Unexpected content after matrix end.", lineNumber);
            }
            if (!started)
            {
                if (SameMarker(value, options.StartMarker!)) { started = true; headersClosed = true; CheckDeclared(); continue; }
                ReadHeader(value, lineNumber);
                continue;
            }
            if (options.EndMarker is not null && SameMarker(value, options.EndMarker))
            { ended = true; continue; }
            if (definition is not null && definition.FooterMarkers.Any(marker => SameMarker(value, marker)))
            {
                ended = true; footerCount = 1; continue;
            }
            if (definition is not null && definition.PreambleMarkers.Any(marker => SameMarker(value, marker))) continue;
            if (options.RowPrefixes.Count > 0)
            {
                var prefix = options.RowPrefixes.FirstOrDefault(prefix => TryStripPrefix(value, prefix, out _));
                if (prefix is null)
                {
                    if (rows.Count == 0) ReadHeader(value, lineNumber);
                    // 有前缀时只读取明确命中的数据行，不把客户其他记录误作矩阵。
                    continue;
                }
                TryStripPrefix(value, prefix, out value);
                headersClosed = true;
            }
            else
            {
                if (value.Length == 0)
                {
                    if (rows.Count == 0) { if (headers.Count > 0) headersClosed = true; continue; }
                    if (options.StartMarker is not null) throw new WaferMapParseException("Empty matrix row.", lineNumber);
                    gapLine = lineNumber; continue;
                }
                if (rows.Count == 0 && !headersClosed && !IsConfiguredRow(value, lineNumber) && ReadHeader(value, lineNumber)) continue;
                if (gapLine > 0) throw new WaferMapParseException("Ambiguous matrix sections; choose explicit markers or prefixes.", gapLine);
            }
            if (rows.Count == 0) CheckDeclared();
            var cells = Tokenize(value, options, lineNumber);
            if (cells.Length == 0) throw new WaferMapParseException("Expected map cells but found an empty row.", lineNumber);
            if (rows.Count == 0) width = cells.Length;
            if (cells.Length != width) throw new WaferMapParseException($"Expected {width} map cells but found {cells.Length}.", lineNumber);
            if (options.DimensionPolicy == TextDimensionPolicy.StrictHeader && mapped.TryGetValue(TextHeaderField.Columns, out var columns)
                && int.Parse(columns.Value, CultureInfo.InvariantCulture) != cells.Length)
                throw new WaferMapParseException($"Expected {columns.Value} map cells but found {cells.Length}.", lineNumber);
            if (strictSymbols)
                foreach (var cell in cells)
                    if (!allowed.Contains(cell)) throw new WaferMapParseException($"Unknown Bin symbol: {cell}.", lineNumber);
            if (options.DimensionPolicy == TextDimensionPolicy.StrictHeader && mapped.TryGetValue(TextHeaderField.Rows, out var expectedRows)
                && rows.Count >= int.Parse(expectedRows.Value, CultureInfo.InvariantCulture))
                throw new WaferMapParseException($"Expected {expectedRows.Value} rows but found more rows.", lineNumber);
            WaferMapParseLimits.ValidateDimensions(width, rows.Count + 1, lineNumber);
            rows.Add((cells, lineNumber));
        }
        if (!started) throw new WaferMapParseException("Missing start marker.");
        if (options.EndMarker is not null && !ended) throw new WaferMapParseException("Missing end marker.");
        if (definition is not null && footerCount < definition.MinFooters) throw new WaferMapParseException("Missing closing block.");
        if (rows.Count == 0) throw new WaferMapParseException("No matrix rows found.");
        CheckDeclared();
        if (options.DimensionPolicy == TextDimensionPolicy.StrictHeader && mapped.TryGetValue(TextHeaderField.Rows, out var declaredRows)
            && int.Parse(declaredRows.Value, CultureInfo.InvariantCulture) != rows.Count)
            throw new WaferMapParseException($"Expected {declaredRows.Value} rows but found {rows.Count} rows.", rows[^1].Line + 1);
        var diagnostics = new List<string>();
        if (mapped.TryGetValue(TextHeaderField.Columns, out var dc) && mapped.TryGetValue(TextHeaderField.Rows, out var dr)
            && (int.Parse(dc.Value, CultureInfo.InvariantCulture) != width || int.Parse(dr.Value, CultureInfo.InvariantCulture) != rows.Count))
        {
            headers["SourceDeclaredDimensions"] = $"{dc.Value} x {dr.Value}";
            diagnostics.Add($"文件头声明 {dc.Value} 列、{dr.Value} 行，实际为 {width} 列、{rows.Count} 行；以实际矩阵为准。");
        }
        headers.TryAdd("SourceFormat", options.PresetId ?? "Custom");
        var symbols = new List<string>();
        var ids = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var cellIds = new ushort[WaferMapParseLimits.ValidateDimensions(width, rows.Count, rows[^1].Line)];
        var position = 0;
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var symbol in row.Cells)
            {
                if (!ids.TryGetValue(symbol, out var id))
                { id = WaferMapParseLimits.NextSymbolId(symbols.Count, row.Line); ids.Add(symbol, id); symbols.Add(symbol); }
                cellIds[position++] = id;
            }
        }
        var sourceRules = (definition?.Rules ?? Array.Empty<BinRule>()).Select(rule => rule.Clone()).ToList();
        foreach (var pair in headers.Where(pair => pair.Key.StartsWith("BinInformation", StringComparison.OrdinalIgnoreCase)))
        {
            var symbol = pair.Key["BinInformation".Length..];
            sourceRules.RemoveAll(rule => rule.Symbol == symbol);
            sourceRules.Add(new BinRule { Symbol = symbol, Category = pair.Value == "PASS" ? BinCategory.Pass : BinCategory.Fail,
                ColorHex = pair.Value == "PASS" ? "#55B96A" : "#E53935", DisplayName = pair.Value, IsConfirmed = true });
        }
        var effectiveRules = sourceRules.Where(rule => ids.ContainsKey(rule.Symbol)).Concat(configuredRules)
            .GroupBy(rule => rule.Symbol).ToDictionary(group => group.Key, group => group.Last().Clone());
        foreach (var symbol in symbols)
            effectiveRules.TryAdd(symbol, new BinRule { Symbol = symbol, DisplayName = symbol });
        if (headers.TryGetValue("WaferMapToolRules", out var savedJson))
        {
            // 文件自身规则必须在摘要校验前恢复，否则规范化重开会产生错误的 Pass/Fail 差异。
            List<BinRule> savedRules;
            try { savedRules = JsonSerializer.Deserialize<List<BinRule>>(savedJson) ?? throw new JsonException("Saved Bin rules are missing."); }
            catch (JsonException error) { throw new WaferMapParseException("Invalid saved Bin rules JSON.", innerException: error); }
            var savedSymbols = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rule in savedRules)
            {
                if (rule is null || rule.DisplayName is null || string.IsNullOrWhiteSpace(rule.Symbol)
                    || rule.Symbol.Any(char.IsWhiteSpace) || !Enum.IsDefined(rule.Category) || !savedSymbols.Add(rule.Symbol))
                    throw new WaferMapParseException("Invalid saved Bin rule.");
                effectiveRules[rule.Symbol] = rule.Clone();
            }
        }
        var hasDie = cellIds.Count(id => !effectiveRules.TryGetValue(symbols[id], out var rule) || rule.Category != BinCategory.NoDie);
        if (mapped.TryGetValue(TextHeaderField.Dies, out var dies) && int.Parse(dies.Value, CultureInfo.InvariantCulture) != hasDie)
            diagnostics.Add($"源芯片计数 {dies.Value} 与实际 {hasDie} 不一致，保留原始数据。");
        var pass = Number(TextHeaderField.Pass); var fail = Number(TextHeaderField.Fail);
        foreach (var (field, category) in new[] { (TextHeaderField.Pass, BinCategory.Pass), (TextHeaderField.Fail, BinCategory.Fail) })
            if (mapped.TryGetValue(field, out var count))
            {
                var actual = cellIds.Count(id => effectiveRules.TryGetValue(symbols[id], out var rule) && rule.Category == category);
                if (actual != int.Parse(count.Value, CultureInfo.InvariantCulture)) diagnostics.Add($"源 {field} 计数 {count.Value} 与已知分类实际 {actual} 不一致；未知分类需确认。");
            }
        if (diagnostics.Count > 0) headers["ImportWarning"] = string.Join("；", diagnostics);
        var metadata = new WaferMapMetadata(Get(TextHeaderField.Device), Get(TextHeaderField.Lot), Get(TextHeaderField.Wafer),
            Get(TextHeaderField.Orientation), pass, fail, width, rows.Count) { AdditionalHeaders = headers };
        return new(new WaferMapDocument(metadata, symbols, cellIds, WaferMapFormat.RowData), rows[0].Line, rows[^1].Line, diagnostics, effectiveRules.Values.ToArray());

        string Get(TextHeaderField field) => mapped.TryGetValue(field, out var item) ? item.Value : "";
        int? Number(TextHeaderField field) => mapped.TryGetValue(field, out var item) ? int.Parse(item.Value, CultureInfo.InvariantCulture) : null;
        void CheckDeclared()
        {
            var required = (definition?.RequiredFields ?? Array.Empty<TextHeaderField>()).AsEnumerable();
            if (options.DimensionPolicy == TextDimensionPolicy.StrictHeader)
                required = required.Concat(new[] { TextHeaderField.Columns, TextHeaderField.Rows });
            foreach (var field in required.Distinct())
                if (!mapped.ContainsKey(field)) throw new WaferMapParseException($"Missing {field} header.");
            if (mapped.TryGetValue(TextHeaderField.Columns, out var c) && mapped.TryGetValue(TextHeaderField.Rows, out var r))
                WaferMapParseLimits.ValidateDimensions(int.Parse(c.Value, CultureInfo.InvariantCulture), int.Parse(r.Value, CultureInfo.InvariantCulture), Math.Max(c.Line, r.Line));
        }
        bool IsConfiguredRow(string value, int lineNumber)
        {
            if (!strictSymbols) return false;
            try
            {
                var cells = Tokenize(value, options, lineNumber);
                return cells.Length > 0 && cells.All(allowed.Contains);
            }
            catch (WaferMapParseException)
            {
                // 仅在定位阶段判断候选；未命中已配置头字段时，正式分词仍会报告同一错误。
                return false;
            }
        }
        bool ReadHeader(string value, int lineNumber)
        {
            var raw = value.StartsWith("//", StringComparison.Ordinal) ? value[2..].TrimStart() : value;
            var match = Header.Match(raw);
            // 配置映射优先于默认头语法，中文别名、自定义分隔符和注释前缀都属于合法输入。
            var matches = options.HeaderMappings.Where(mapping =>
                    !(mapping.Prefix.Length == 0 && value.StartsWith("//", StringComparison.Ordinal))
                    && value.StartsWith(mapping.Prefix, StringComparison.OrdinalIgnoreCase))
                .Select(mapping => (Mapping: mapping, Match: Regex.Match(value[mapping.Prefix.Length..].Trim(),
                    @"(?:^|,)\s*" + Regex.Escape(mapping.Alias) + @"\s*" + Regex.Escape(mapping.Separator) + @"\s*(?<v>[^,]*)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
                .Where(item => item.Match.Success).ToArray();
            if (!match.Success && matches.Length == 0) return false;
            // 裸矩阵没有外部边界时，只能跳过配置明确识别的头；未知首行必须接受符号校验。
            if (strictSymbols && options.StartMarker is null && options.RowPrefixes.Count == 0 && matches.Length == 0) return false;
            var key = match.Success ? match.Groups["key"].Value.Trim() : matches[0].Mapping.Alias;
            var content = match.Success ? match.Groups["value"].Value.Trim() : matches[0].Match.Groups["v"].Value.Trim();
            if (key.Equals("BinInformation", StringComparison.OrdinalIgnoreCase))
            {
                var parts = content.Split(',').Select(part => part.Trim()).ToArray();
                if (parts.Length != 3 || parts[0].Length == 0 || !int.TryParse(parts[1], out var n) || n < 0
                    || !(parts[2].Equals("PASS", StringComparison.OrdinalIgnoreCase) || parts[2].Equals("FAIL", StringComparison.OrdinalIgnoreCase)))
                    throw new WaferMapParseException("Invalid BinInformation definition.", lineNumber);
                key += parts[0]; content = parts[2].ToUpperInvariant();
                if (headers.TryGetValue(key, out var previous) && previous != content) throw new WaferMapParseException("Conflicting BinInformation definition.", lineNumber);
            }
            headers[key] = content;
            if (key.StartsWith("SourceHeader.", StringComparison.OrdinalIgnoreCase)) return true;
            foreach (var item in matches)
            {
                var mapping = item.Mapping;
                var fieldMatch = item.Match;
                var fieldValue = fieldMatch.Groups["v"].Value.Trim();
                if (mapped.ContainsKey(mapping.Field) && mapping.Field is not (TextHeaderField.Dies or TextHeaderField.Pass or TextHeaderField.Fail))
                    throw new WaferMapParseException($"Duplicate {mapping.Field} header.", lineNumber);
                if (mapping.Field is TextHeaderField.Columns or TextHeaderField.Rows or TextHeaderField.Pass or TextHeaderField.Fail or TextHeaderField.Dies)
                {
                    if (!int.TryParse(fieldValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || number < 0
                        || mapping.Field is TextHeaderField.Columns or TextHeaderField.Rows && number == 0)
                        throw new WaferMapParseException($"{mapping.Alias} header must be a {(mapping.Field is TextHeaderField.Columns or TextHeaderField.Rows ? "positive integer" : "non-negative integer")}.", lineNumber);
                }
                mapped.TryAdd(mapping.Field, (fieldValue, lineNumber));
                if (mapping.Field is TextHeaderField.Device or TextHeaderField.Lot or TextHeaderField.Wafer or TextHeaderField.Orientation or TextHeaderField.Columns or TextHeaderField.Rows)
                {
                    headers.Remove(key);
                    headers["SourceHeader." + key] = content;
                }
            }
            return true;
        }
    }

    internal static bool SameMarker(string value, string marker)
        => Regex.Replace(value, @"\s+", "").Equals(Regex.Replace(marker, @"\s+", ""), StringComparison.OrdinalIgnoreCase);

    internal static bool TryStripPrefix(string value, string prefix, out string remainder)
    {
        var parts = prefix.Trim().Split(':');
        var pattern = @"^\s*" + string.Join(@"\s*:\s*", parts.Select(part => Regex.Escape(part.Trim())));
        var match = Regex.Match(value, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        remainder = match.Success ? value[match.Length..].Trim() : value;
        return match.Success;
    }

    private static string[] Tokenize(string value, TextImportOptions options, int line)
    {
        if (options.CellFormat == TextCellFormat.Characters)
        {
            if (value.Any(char.IsWhiteSpace)) throw new WaferMapParseException("Unexpected whitespace inside character matrix.", line);
            return value.Select(character => character.ToString()).ToArray();
        }
        if (options.CellFormat == TextCellFormat.Whitespace)
            return value.Length == 0 ? Array.Empty<string>() : Regex.Split(value, @"\s+");
        // CSV 字段位置必须保留；引号只在字段起点合法，双引号表示字段内的一个引号。
        var fields = new List<string>(); var buffer = new StringBuilder();
        var quoted = false; var closed = false;
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (quoted)
            {
                if (ch != '"') buffer.Append(ch);
                else if (i + 1 < value.Length && value[i + 1] == '"') { buffer.Append('"'); i++; }
                else { quoted = false; closed = true; }
            }
            else if (value.AsSpan(i).StartsWith(options.Delimiter, StringComparison.Ordinal))
            { Add(); i += options.Delimiter.Length - 1; }
            else if (ch == '"')
            {
                if (buffer.Length != 0 || closed) throw new WaferMapParseException("Invalid CSV quote.", line);
                quoted = true;
            }
            else
            {
                if (closed) { if (!char.IsWhiteSpace(ch)) throw new WaferMapParseException("Content after CSV quote.", line); }
                else buffer.Append(ch);
            }
        }
        if (quoted) throw new WaferMapParseException("Unclosed CSV quote.", line);
        Add(); return fields.ToArray();
        void Add()
        {
            var field = buffer.ToString().Trim();
            if (field.Length == 0) field = options.EmptyFieldSymbol ?? throw new WaferMapParseException("Empty CSV field; configure a NoDie symbol.", line);
            if (field.Any(char.IsWhiteSpace)) throw new WaferMapParseException("Bin symbol cannot contain whitespace.", line);
            fields.Add(field); buffer.Clear(); closed = false;
        }
    }
}

internal sealed record TextImportDefinition(TextImportOptions Options, string[] PreambleMarkers, string[] FooterMarkers,
    int MinFooters, int MaxFooters, TextHeaderField[] RequiredFields, BinRule[] Rules);
