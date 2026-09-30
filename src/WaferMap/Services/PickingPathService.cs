using WaferMap.Models;
using WaferMap.Rules;
using WaferMap.Interaction;
namespace WaferMap.Services;

public enum PickingAxis { Rows, Columns }
public enum PickingCorner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>按显示坐标蛇形扫描，再映射为原地图索引；可见性不影响挑料资格。</summary>
public static class PickingPathService
{
    public static IReadOnlyList<int> Build(WaferMapDocument document, BinRuleSet rules,
        IEnumerable<string> symbols, PickingAxis axis, PickingCorner corner)
        => Build(document, rules, symbols, axis, corner, RotationAngle.Degrees0, false, false);

    public static IReadOnlyList<int> Build(WaferMapDocument document, BinRuleSet rules,
        IEnumerable<string> symbols, PickingAxis axis, PickingCorner corner,
        RotationAngle rotation, bool invertX, bool invertY)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(symbols);
        if (!Enum.IsDefined(axis) || !Enum.IsDefined(corner)) throw new ArgumentOutOfRangeException(nameof(axis));
        if (!Enum.IsDefined(rotation)) throw new ArgumentOutOfRangeException(nameof(rotation));
        var eligible = symbols.Where(symbol => rules.GetRule(symbol).Category != BinCategory.NoDie).ToHashSet(StringComparer.Ordinal);
        var result = new List<int>();
        if (eligible.Count == 0) return result;
        var right = corner is PickingCorner.TopRight or PickingCorner.BottomRight;
        var bottom = corner is PickingCorner.BottomLeft or PickingCorner.BottomRight;
        var rows = axis == PickingAxis.Rows;
        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, rotation, invertX, invertY);
        var outerCount = rows ? displaySize.Y : displaySize.X;
        var innerCount = rows ? displaySize.X : displaySize.Y;
        var reverseOuter = rows ? bottom : right;
        var reverseInner = rows ? right : bottom;
        for (var outer = 0; outer < outerCount; outer++)
        {
            var major = reverseOuter ? outerCount - 1 - outer : outer;
            // 空行/列也影响方向，不能按实际挑到芯片的行数交替。
            var reverse = reverseInner ^ ((outer & 1) != 0);
            for (var inner = 0; inner < innerCount; inner++)
            {
                var minor = reverse ? innerCount - 1 - inner : inner;
                var x = rows ? minor : major;
                var y = rows ? major : minor;
                // 扫描以屏幕行列为准，但定位和已挑标记仍使用原芯片索引。
                var original = RotationMath.ToOriginal(x, y, document.Width, document.Height, rotation, invertX, invertY);
                if (eligible.Contains(document.GetSymbol(original.X, original.Y)))
                    result.Add(document.GetCellIndex(original.X, original.Y));
            }
        }
        return result;
    }
}
