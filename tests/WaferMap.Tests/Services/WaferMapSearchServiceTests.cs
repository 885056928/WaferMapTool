using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class WaferMapSearchServiceTests
{
    [Fact]
    public void Search_ByCoordinate_ReturnsOneCell()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "1,1");

        Assert.Equal(new[] { document.GetCellIndex(1, 1) }, result);
    }

    [Fact]
    public void Search_BySymbol_IsCaseInsensitive()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ K k\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "k");

        Assert.Equal(new[] { document.GetCellIndex(1, 0), document.GetCellIndex(2, 0) }, result);
    }

    [Fact]
    public void Search_ByDisplayName_ReturnsMatchingCells()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 1\n\n$ K .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "pass");

        Assert.Equal(new[] { document.GetCellIndex(0, 0) }, result);
    }

    [Fact]
    public void Search_OutsideCoordinateRange_ReturnsEmpty()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "3,0");

        Assert.Empty(result);
    }

    [Fact]
    public void Search_ByVeryLongCoordinate_ReturnsEmpty()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "999999999999999999999,0");

        Assert.Empty(result);
    }

    [Fact]
    public void Search_EmptyQuery_ReturnsEmpty()
    {
        var document = new TextWaferMapParser().Parse("X : 3\nY : 2\n\n$ $ .\nK $ .\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        var result = WaferMapSearchService.Search(document, rules, "   ");

        Assert.Empty(result);
    }
}
