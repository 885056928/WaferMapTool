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
}