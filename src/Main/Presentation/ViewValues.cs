using WaferMap.Models;
namespace Main.Presentation;
public static class ViewValues
{
    public static IReadOnlyList<BinCategory> BinCategories { get; } = Enum.GetValues<BinCategory>();
}
