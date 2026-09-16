namespace WaferMap.Models;

public sealed class BinCategoryVisibility
{
    public bool NoDie { get; set; } = true;
    public bool Pass { get; set; } = true;
    public bool Fail { get; set; } = true;
    public bool Custom { get; set; } = true;

    public bool IsVisible(BinCategory category) => category switch
    {
        BinCategory.NoDie => NoDie,
        BinCategory.Pass => Pass,
        BinCategory.Fail => Fail,
        _ => Custom
    };

    public bool SetVisible(BinCategory category, bool isVisible)
    {
        if (IsVisible(category) == isVisible)
        {
            return false;
        }

        switch (category)
        {
            case BinCategory.NoDie:
                NoDie = isVisible;
                break;
            case BinCategory.Pass:
                Pass = isVisible;
                break;
            case BinCategory.Fail:
                Fail = isVisible;
                break;
            default:
                Custom = isVisible;
                break;
        }

        return true;
    }
}
