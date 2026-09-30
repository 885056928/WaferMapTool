using WaferMap.Models;
using WaferMap.Rules;

namespace WaferMap.Services;

/// <summary>在有芯片的网格上进行八方向 A* 寻路；路径包含 A、B 两端的原始单元格索引。</summary>
public static class AStarPathService
{
    private const int StraightCost = 10;
    private const int DiagonalCost = 14;

    /// <summary>返回最短路径；端点为空芯片或不可达时返回空集合。斜向移动不允许穿过障碍夹角。</summary>
    public static IReadOnlyList<int> Find(WaferMapDocument document, BinRuleSet rules, int startIndex, int endIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rules);
        if ((uint)startIndex >= (uint)document.CellCount) throw new ArgumentOutOfRangeException(nameof(startIndex));
        if ((uint)endIndex >= (uint)document.CellCount) throw new ArgumentOutOfRangeException(nameof(endIndex));
        cancellationToken.ThrowIfCancellationRequested();
        // 显示隐藏不改变实体是否存在；只以 NoDie 分类作为障碍。
        var passableSymbols = document.Symbols.Select(symbol => rules.GetRule(symbol).Category != BinCategory.NoDie).ToArray();
        bool Passable(int index) => passableSymbols[document.CellSymbolIds.Span[index]];
        if (!Passable(startIndex) || !Passable(endIndex)) return Array.Empty<int>();
        if (startIndex == endIndex) return new[] { startIndex };

        var costs = new int[document.CellCount]; Array.Fill(costs, int.MaxValue);
        var parents = new int[document.CellCount]; Array.Fill(parents, -1);
        var queue = new PriorityQueue<(int Index, int Cost), (int Estimate, int Distance, int Sequence)>();
        var sequence = 0;
        var endX = endIndex % document.Width; var endY = endIndex / document.Width;
        int Estimate(int x, int y)
        {
            var dx = Math.Abs(x - endX); var dy = Math.Abs(y - endY);
            // 八方向使用对角距离启发式，与直走/斜走代价一致，不能使用会高估斜走代价的曼哈顿距离。
            return DiagonalCost * Math.Min(dx, dy) + StraightCost * Math.Abs(dx - dy);
        }
        costs[startIndex] = 0;
        var initialDistance = Estimate(startIndex % document.Width, startIndex / document.Width);
        queue.Enqueue((startIndex, 0), (initialDistance, initialDistance, sequence++));
        while (queue.TryDequeue(out var current, out _))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (current.Cost != costs[current.Index]) continue;
            if (current.Index == endIndex)
            {
                var path = new List<int>();
                for (var index = endIndex; index != -1; index = parents[index])
                {
                    cancellationToken.ThrowIfCancellationRequested(); path.Add(index);
                }
                path.Reverse(); return path.ToArray();
            }
            var x = current.Index % document.Width; var y = current.Index / document.Width;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var nextX = x + dx; var nextY = y + dy;
                if ((uint)nextX >= (uint)document.Width || (uint)nextY >= (uint)document.Height) continue;
                var next = nextY * document.Width + nextX;
                if (!Passable(next)) continue;
                var diagonal = dx != 0 && dy != 0;
                if (diagonal && (!Passable(y * document.Width + nextX) || !Passable(nextY * document.Width + x))) continue;
                var cost = current.Cost + (diagonal ? DiagonalCost : StraightCost);
                if (cost >= costs[next]) continue;
                costs[next] = cost; parents[next] = current.Index;
                var distance = Estimate(nextX, nextY);
                queue.Enqueue((next, cost), (cost + distance, distance, sequence++));
            }
        }
        return Array.Empty<int>();
    }
}
