using WaferMap.Models;
using WaferMap.Rules;
using WaferMap.Interaction;
namespace WaferMap.Services;

public enum PickingAxis { Rows, Columns }
public enum PickingCorner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>按显示坐标蛇形扫描，再映射为原地图索引；可见性不影响挑料资格。</summary>
public static class PickingPathService
{
    /// <summary>
    /// 将已按显示坐标扫描、截取首颗后的候选序列转换为移动与挑料步骤。
    /// 缩短的下一行/列通过空走到当前尾端后反向挑料衔接；其余间隙使用八方向 A*。
    /// 无实体芯片连通路径时抛出 <see cref="InvalidOperationException"/>，不允许跨空区跳转。
    /// </summary>
    public static IReadOnlyList<PickingStep> BuildSteps(WaferMapDocument document, BinRuleSet rules,
        IReadOnlyList<int> scanPath, PickingAxis axis, PickingCorner corner,
        RotationAngle rotation, bool invertX, bool invertY)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(scanPath);
        if (!Enum.IsDefined(axis) || !Enum.IsDefined(corner) || !Enum.IsDefined(rotation))
            throw new ArgumentOutOfRangeException(nameof(axis));
        var steps = new List<PickingStep>();
        var rows = axis == PickingAxis.Rows;
        var size = RotationMath.GetDisplaySize(document.Width, document.Height, rotation);
        var outerCount = rows ? size.Y : size.X;
        var innerCount = rows ? size.X : size.Y;
        var reverseOuter = rows
            ? corner is PickingCorner.BottomLeft or PickingCorner.BottomRight
            : corner is PickingCorner.TopRight or PickingCorner.BottomRight;
        var reverseInner = rows
            ? corner is PickingCorner.TopRight or PickingCorner.BottomRight
            : corner is PickingCorner.BottomLeft or PickingCorner.BottomRight;
        var passable = document.Symbols.Select(symbol => rules.GetRule(symbol).Category != BinCategory.NoDie).ToArray();
        bool Passable(int index) => passable[document.CellSymbolIds.Span[index]];
        CellCoordinate Display(int index) => RotationMath.ToDisplay(index % document.Width, index / document.Width,
            document.Width, document.Height, rotation, invertX, invertY);
        int Major(int index) { var cell = Display(index); return rows ? cell.Y : cell.X; }
        int Minor(int index) { var cell = Display(index); return rows ? cell.X : cell.Y; }
        int Original(int major, int minor)
        {
            var cell = RotationMath.ToOriginal(rows ? minor : major, rows ? major : minor,
                document.Width, document.Height, rotation, invertX, invertY);
            return document.GetCellIndex(cell.X, cell.Y);
        }
        void Travel(int destination, bool pick)
        {
            if (steps.Count == 0)
            {
                steps.Add(new PickingStep(destination, pick));
                return;
            }
            var current = steps[^1].CellIndex;
            if (current == destination)
            {
                if (pick) steps.Add(new PickingStep(destination, true));
                return;
            }
            var dx = Math.Abs(current % document.Width - destination % document.Width);
            var dy = Math.Abs(current / document.Width - destination / document.Width);
            if (dx == 0 || dy == 0)
            {
                var stride = Math.Sign(destination - current) * (dx == 0 ? document.Width : 1);
                var distance = Math.Max(dx, dy);
                var straight = true;
                for (var i = 1; i <= distance; i++)
                    if (!Passable(current + i * stride)) { straight = false; break; }
                if (straight)
                {
                    // 全实体直线已是最短路径，逐格追加，避免每个未勾选 Bin 都分配整图 A* 数组。
                    for (var i = 1; i <= distance; i++)
                        steps.Add(new PickingStep(current + i * stride, pick && i == distance));
                    return;
                }
            }
            // 相邻斜走仍须满足现有 A* 的禁止穿角规则。
            if (dx == 1 && dy == 1
                && Passable(current / document.Width * document.Width + destination % document.Width)
                && Passable(destination / document.Width * document.Width + current % document.Width))
            {
                steps.Add(new PickingStep(destination, pick));
                return;
            }
            var path = AStarPathService.Find(document, rules, current, destination);
            if (path.Count == 0)
            {
                var from = Display(current);
                var to = Display(destination);
                throw new InvalidOperationException($"显示坐标 ({from.X}, {from.Y}) 与 ({to.X}, {to.Y}) 之间无可通行路径，无法继续模拟挑料。");
            }
            for (var i = 1; i < path.Count; i++)
                steps.Add(new PickingStep(path[i], pick && i == path.Count - 1));
        }

        for (var start = 0; start < scanPath.Count;)
        {
            var major = Major(scanPath[start]);
            var end = start + 1;
            while (end < scanPath.Count && Major(scanPath[end]) == major) end++;
            var outer = reverseOuter ? outerCount - 1 - major : major;
            var direction = reverseInner ^ ((outer & 1) != 0) ? -1 : 1;
            var last = scanPath[end - 1];
            var tail = end;
            int? staging = null;
            if (end < scanPath.Count && Math.Abs(Major(scanPath[end]) - major) == 1)
            {
                var aligned = Minor(scanPath[end]);
                var lastMinor = Minor(last);
                if (direction * (lastMinor - aligned) > 0)
                {
                    // 与下一行/列的首颗对齐处无芯片时，沿当前方向找到前方下一颗实体芯片。
                    for (var minor = aligned; (uint)minor < (uint)innerCount
                        && direction * (lastMinor - minor) >= 0; minor += direction)
                    {
                        var candidate = Original(major, minor);
                        if (!Passable(candidate)) continue;
                        staging = candidate;
                        tail = start;
                        while (tail < end && direction * (Minor(scanPath[tail]) - minor) < 0) tail++;
                        // 首颗设置仍保证第一颗实际挑料位置；已挑的首颗可以作为后续空走节点。
                        if (start == 0) tail = Math.Max(1, tail);
                        break;
                    }
                }
            }
            for (var i = start; i < tail; i++) Travel(scanPath[i], true);
            if (staging is { } cell && tail < end)
            {
                Travel(cell, false);
                Travel(last, true);
                for (var i = end - 2; i >= tail; i--) Travel(scanPath[i], true);
                // 对齐处可能属于未勾选的 Bin，或是本轮已挑芯片；仅移动，不重复挑料。
                Travel(cell, false);
            }
            start = end;
        }
        return steps;
    }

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
