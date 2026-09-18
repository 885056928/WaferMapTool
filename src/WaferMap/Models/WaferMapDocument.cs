namespace WaferMap.Models;

public sealed class WaferMapDocument
{
    private readonly ushort[] _cellSymbolIds;

    public WaferMapDocument(
        WaferMapMetadata metadata,
        IReadOnlyList<string> symbols,
        ushort[] cellSymbolIds,
        WaferMapFormat format = WaferMapFormat.Classic)
    {
        Metadata = metadata;
        Symbols = symbols.ToArray();
        _cellSymbolIds = cellSymbolIds;
        Format = format;
    }

    public WaferMapMetadata Metadata { get; }
    public WaferMapFormat Format { get; }
    public int Width => Metadata.Columns;
    public int Height => Metadata.Rows;
    public int CellCount => Width * Height;
    public IReadOnlyList<string> Symbols { get; }
    public ReadOnlyMemory<ushort> CellSymbolIds => _cellSymbolIds;

    public int GetCellIndex(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
        {
            throw new ArgumentOutOfRangeException($"Cell ({x}, {y}) is outside the map.");
        }

        return y * Width + x;
    }

    public ushort GetSymbolId(int x, int y) => _cellSymbolIds[GetCellIndex(x, y)];

    public string GetSymbol(int x, int y) => Symbols[GetSymbolId(x, y)];

    public WaferMapDocument WithCellSymbol(
        IReadOnlyCollection<int> cellIndices,
        string symbol)
    {
        ArgumentNullException.ThrowIfNull(cellIndices);
        if (cellIndices.Count == 0)
        {
            return this;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (symbol.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("Bin symbols cannot contain whitespace.", nameof(symbol));
        }

        var symbols = Symbols.ToList();
        var symbolId = symbols.IndexOf(symbol);
        if (symbolId < 0)
        {
            symbolId = symbols.Count;
            symbols.Add(symbol);
        }

        var cellIds = (ushort[])_cellSymbolIds.Clone();
        foreach (var index in cellIndices)
        {
            if ((uint)index >= (uint)cellIds.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(cellIndices), index, "Cell index is outside the map.");
            }

            cellIds[index] = checked((ushort)symbolId);
        }

        return new WaferMapDocument(Metadata, symbols, cellIds, Format);
    }
}
