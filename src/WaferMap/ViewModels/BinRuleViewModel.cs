using WaferMap.Models;

namespace WaferMap.ViewModels;

/// <summary>
/// 单条 Bin 规则的可编辑投影：属性变化同时通知绑定和规则应用流程。
/// </summary>
public sealed class BinRuleViewModel : ObservableObject
{
    #region 规则字段

    private BinCategory _category;
    private string _displayName;
    private string _colorHex;
    private bool _isVisible;
    private bool _includeInStatistics;
    private bool _excludeFromYield;
    private bool _isConfirmed;

    #endregion

    #region 从规则初始化

    public BinRuleViewModel(BinRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        Symbol = rule.Symbol;
        _category = rule.Category;
        _displayName = rule.DisplayName;
        _colorHex = rule.ColorHex;
        _isVisible = rule.IsVisible;
        _includeInStatistics = rule.IncludeInStatistics;
        _excludeFromYield = rule.ExcludeFromYield;
        _isConfirmed = rule.IsConfirmed;
    }

    #endregion

    #region 规则绑定属性

    public string Symbol { get; }

    public BinCategory Category
    {
        get => _category;
        set { if (SetProperty(ref _category, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public string DisplayName
    {
        get => _displayName;
        set { if (SetProperty(ref _displayName, value ?? string.Empty)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public string ColorHex
    {
        get => _colorHex;
        set { if (SetProperty(ref _colorHex, value ?? string.Empty)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public bool IsVisible
    {
        get => _isVisible;
        set { if (SetProperty(ref _isVisible, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public bool IncludeInStatistics
    {
        get => _includeInStatistics;
        set { if (SetProperty(ref _includeInStatistics, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public bool ExcludeFromYield
    {
        get => _excludeFromYield;
        set { if (SetProperty(ref _excludeFromYield, value)) Changed?.Invoke(this, EventArgs.Empty); }
    }

    public bool IsConfirmed
    {
        get => _isConfirmed;
        set
        {
            if (SetProperty(ref _isConfirmed, value))
            {
                RaisePropertyChanged(nameof(StatusText));
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string StatusText => IsConfirmed ? "已确认" : "待确认";

    #endregion

    #region 变更通知

    public event EventHandler? Changed;

    #endregion

    #region 转换为领域规则

    public BinRule ToRule() => new()
    {
        Symbol = Symbol,
        Category = Category,
        DisplayName = DisplayName,
        ColorHex = ColorHex,
        IsVisible = IsVisible,
        IncludeInStatistics = IncludeInStatistics,
        ExcludeFromYield = ExcludeFromYield,
        IsConfirmed = IsConfirmed
    };

    #endregion
}
