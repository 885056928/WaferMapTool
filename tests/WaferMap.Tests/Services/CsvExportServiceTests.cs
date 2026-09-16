using System.Text;
using WaferMap.Models;
using WaferMap.Parsing;
using WaferMap.Rules;
using WaferMap.Services;
using Xunit;

namespace WaferMap.Tests.Services;

public sealed class CsvExportServiceTests
{
    [Fact]
    public void Export_WritesUtf8BomAndRotatedCoordinates()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "map.csv");
        var document = new TextWaferMapParser().Parse("X : 2\nY : 1\n\n$ K\n");
        var rules = BinRuleSet.CreateDefault().MergeDiscoveredSymbols(document.Symbols);

        CsvExportService.Export(path, document, rules, RotationAngle.Degrees90);
        var bytes = File.ReadAllBytes(path);
        var text = File.ReadAllText(path, Encoding.UTF8);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Contains("OriginalX,OriginalY,DisplayX,DisplayY,Symbol,Category,DisplayName,IsVisible,IncludeInStatistics", text);
        Assert.Contains("0,0,0,0,$,Pass,Pass,True,True", text);
        Assert.Contains("1,0,0,1,K,Fail,K,True,True", text);
    }

    [Fact]
    public void Export_EscapesCsvFieldsAndWritesRuleFlags()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "escaped.csv");
        var document = new TextWaferMapParser().Parse("X : 1\nY : 1\n\nK\n");
        var rules = BinRuleSet.CreateDefault().ReplaceRules(
        [
            new BinRule
            {
                Symbol = "K",
                Category = BinCategory.Fail,
                DisplayName = "Fail, \"quoted\"\nnext",
                IsVisible = false,
                IncludeInStatistics = false
            }
        ]);

        CsvExportService.Export(path, document, rules, RotationAngle.Degrees0);
        var text = File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n");

        Assert.Contains(
            "0,0,0,0,K,Fail,\"Fail, \"\"quoted\"\"\nnext\",False,False",
            text);
    }
}