using WaferMap.Models;

namespace WaferMap.Interaction;

public static class SelectionService
{
    /// <summary>框选累积合并，单颗增选使用切换；按索引排序并去重，避免批量编辑重复统计。</summary>
    public static IReadOnlyList<int> Combine(IReadOnlySet<int> current, IReadOnlyList<int> incoming, bool toggle)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(incoming);
        var result = current.ToHashSet();
        if (toggle) result.SymmetricExceptWith(incoming);
        else result.UnionWith(incoming);
        return result.Order().ToArray();
    }

    public static IReadOnlyList<int> GetIndices(
        WaferMapDocument document,
        ViewportState viewport,
        double startX,
        double startY,
        double endX,
        double endY,
        double viewportWidth,
        double viewportHeight)
    {
        var left = Math.Min(startX, endX);
        var right = Math.Max(startX, endX);
        var top = Math.Min(startY, endY);
        var bottom = Math.Max(startY, endY);
        var result = new List<int>();
        var displaySize = RotationMath.GetDisplaySize(document.Width, document.Height, viewport.Rotation, viewport.InvertX, viewport.InvertY);

        for (var displayY = 0; displayY < displaySize.Y; displayY++)
        {
            for (var displayX = 0; displayX < displaySize.X; displayX++)
            {
                var topLeft = viewport.DisplayToScreen(displayX, displayY, viewportWidth, viewportHeight);
                var bottomRight = viewport.DisplayToScreen(displayX + 1, displayY + 1, viewportWidth, viewportHeight);
                var cellLeft = Math.Min(topLeft.X, bottomRight.X);
                var cellRight = Math.Max(topLeft.X, bottomRight.X);
                var cellTop = Math.Min(topLeft.Y, bottomRight.Y);
                var cellBottom = Math.Max(topLeft.Y, bottomRight.Y);

                if (cellRight >= left && cellLeft <= right && cellBottom >= top && cellTop <= bottom)
                {
                    var original = RotationMath.ToOriginal(displayX, displayY, document.Width, document.Height, viewport.Rotation, viewport.InvertX, viewport.InvertY);
                    result.Add(document.GetCellIndex(original.X, original.Y));
                }
            }
        }

        return result;
    }
}
