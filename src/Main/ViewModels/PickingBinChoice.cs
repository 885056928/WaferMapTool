using Main.Infrastructure;
namespace Main.ViewModels;

/// <summary>本轮候选 Bin 的勾选状态，不修改原始 Bin 规则。</summary>
internal sealed class PickingBinChoice(string symbol, string label, bool selected) : ObservableObject
{
    #region 属性
    private bool _isSelected = selected;
    public string Symbol { get; } = symbol;
    public string Label { get; } = label;
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
    #endregion
}
