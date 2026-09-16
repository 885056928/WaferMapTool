using WaferMap.Models;
using WaferMap.ViewModels;
using Xunit;

namespace WaferMap.Tests.ViewModels;

public sealed class BinRuleViewModelTests
{
    [Fact]
    public void ConstructorAndToRule_PreserveUnconfirmedState()
    {
        var rule = new BinRule
        {
            Symbol = "K",
            Category = BinCategory.Fail,
            DisplayName = "K",
            ColorHex = "#123456",
            IsVisible = true,
            IncludeInStatistics = true,
            IsConfirmed = false
        };

        var viewModel = new BinRuleViewModel(rule);
        viewModel.Category = BinCategory.Custom;
        viewModel.DisplayName = "Metal short";

        var roundTrip = viewModel.ToRule();

        Assert.False(viewModel.IsConfirmed);
        Assert.False(roundTrip.IsConfirmed);
        Assert.Equal(BinCategory.Custom, roundTrip.Category);
        Assert.Equal("Metal short", roundTrip.DisplayName);
    }
}
