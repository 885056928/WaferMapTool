namespace WaferMap.Parsing;

internal static class WaferMapParseLimits
{
    // Bound allocations before splitting text or reserving matrix storage.
    internal const int MaxTextLength = 64 * 1024 * 1024;
    internal const int MaxCells = 4_000_000;

    internal static void ValidateText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxTextLength)
        {
            throw new WaferMapParseException($"Map text exceeds the limit of {MaxTextLength} characters.");
        }
    }

    internal static int ValidateDimensions(int columns, int rows, int lineNumber)
    {
        var cells = (long)columns * rows;
        if (cells > MaxCells)
        {
            throw new WaferMapParseException($"Map dimensions exceed the limit of {MaxCells} cells.", lineNumber);
        }

        return (int)cells;
    }

    internal static ushort NextSymbolId(int count, int lineNumber)
    {
        if (count > ushort.MaxValue)
        {
            throw new WaferMapParseException("Map exceeds the limit of 65536 distinct symbols.", lineNumber);
        }

        return (ushort)count;
    }
}
