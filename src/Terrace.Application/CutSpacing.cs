namespace Terrace.Application;

/// <summary>One axis of an integer seat grid. Neither operation changes cut size or z-order.</summary>
public static class CutSpacing
{
    // At most one extra cell in the direction of travel. Moving away from a
    // guide always works, even for single-key nudges.
    public static int Snap(int origin, int target, int length, int extent, int margin)
    {
        if (length <= 0 || margin < 0 || extent < length || origin == target) return target;
        var last = extent - length;
        if (last < margin * 2 || target < 0 || target > last) return target;
        bool OnGuide(int start) => start == margin || start == last - margin || start == last / 2;
        if (OnGuide(target)) return target;
        var neighbour = target + (target > origin ? 1 : -1);
        return OnGuide(neighbour) ? neighbour : target;
    }

    /// <summary>Preserve spatial order. A tie uses the original layer order.
    /// Gaps differ by at most one cell when an exact split is impossible.</summary>
    public static int[]? Spread(IReadOnlyList<(int Start,int Length)> intervals, int extent, int margin)
    {
        if (intervals.Count < 2 || margin < 0 || extent <= 0 || intervals.Any(c => c.Length <= 0)) return null;
        var free = extent - 2L * margin - intervals.Sum(c => (long)c.Length);
        if (free < 0) return null;
        var order = Enumerable.Range(0,intervals.Count).OrderBy(i => intervals[i].Start).ToArray();
        var result = new int[order.Length];
        var cursor = margin;
        for (var index = 0; index < order.Length; index++)
        {
            var id = order[index];
            result[id] = cursor + (int)(free * index / (order.Length - 1));
            cursor += intervals[id].Length;
        }
        return result;
    }
}
