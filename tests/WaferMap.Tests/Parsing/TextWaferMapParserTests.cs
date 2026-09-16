using WaferMap.Parsing;
using Xunit;

namespace WaferMap.Tests.Parsing;

public sealed class TextWaferMapParserTests
{
    private static string SamplePath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/KQ06005_04.txt"));

    [Fact]
    public void Parse_SampleFile_ReadsHeaderAndFullMatrix()
    {
        var document = new TextWaferMapParser().Parse(File.ReadAllText(SamplePath));

        Assert.Equal(63, document.Width);
        Assert.Equal(123, document.Height);
        Assert.Equal("KQ06005", document.Metadata.LotNo);
        Assert.Equal("KQ06005_04", document.Metadata.WaferId);
        Assert.Equal(5637, document.Metadata.HeaderPass);
        Assert.Equal(572, document.Metadata.HeaderFail);
        Assert.Equal(7749, document.CellCount);
        Assert.Equal("$", document.GetSymbol(31, 0));
        Assert.Equal(".", document.GetSymbol(0, 0));
    }

    [Fact]
    public void Parse_TrimsTrailingJsonFragmentsAfterMatrix()
    {
        var text = "X : 2\nY : 2\n\n$ .\nK $\n},\n}";
        var document = new TextWaferMapParser().Parse(text);

        Assert.Equal(new[] { "$", ".", "K" }, document.Symbols.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("X : 2\nY : 1\n", null)]
    [InlineData("X : 2\nY : 1\n\n$ . K\n", 4)]
    public void Parse_InvalidRow_ThrowsWithLineNumber(string text, int? expectedLine)
    {
        var error = Assert.Throws<WaferMapParseException>(() => new TextWaferMapParser().Parse(text));

        Assert.Equal(expectedLine, error.LineNumber);
    }
}