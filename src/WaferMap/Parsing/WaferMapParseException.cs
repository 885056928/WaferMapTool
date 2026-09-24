namespace WaferMap.Parsing;

public sealed class WaferMapParseException : Exception
{
    public WaferMapParseException(string message, int? lineNumber = null, Exception? innerException = null)
        : base(message, innerException)
    {
        LineNumber = lineNumber;
    }

    public int? LineNumber { get; }
}