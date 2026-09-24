namespace WaferMap.Rendering;

public static class CoordinateAxisTicks
{
    public static IReadOnlyList<int> CreateTicks(
        int startIndex,
        int endExclusive,
        double zoom,
        double minimumSpacing)
    {
        if (endExclusive <= startIndex)
        {
            return Array.Empty<int>();
        }

        var step = CalculateNiceStep(zoom, minimumSpacing);
        var first = (int)(Math.Ceiling(startIndex / step) * step);
        var ticks = new List<int>();
        if (first > startIndex)
        {
            ticks.Add(startIndex);
        }

        var increment = Math.Max(1, (int)Math.Round(step));
        for (var value = first; value < endExclusive; value += increment)
        {
            ticks.Add(value);
        }

        return ticks;
    }

    public static double CalculateNiceStep(double zoom, double minimumSpacing)
    {
        if (zoom <= 0 || minimumSpacing <= 0)
        {
            return 1;
        }

        var spacingInMapUnits = minimumSpacing / zoom;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(spacingInMapUnits)));
        var normalized = spacingInMapUnits / magnitude;
        var niceNormalized = normalized switch
        {
            <= 1 => 1,
            <= 2 => 2,
            <= 5 => 5,
            _ => 10
        };

        return niceNormalized * magnitude;
    }
}