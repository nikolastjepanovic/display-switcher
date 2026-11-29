namespace DisplaySwitcher.Core.Layout;

/// <summary>A display's rectangle on the Windows virtual desktop, in physical pixels.</summary>
public readonly record struct DisplayRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    public bool ContainsOrigin => X <= 0 && Y <= 0 && Right > 0 && Bottom > 0;

    public bool OverlapsVertically(DisplayRect other) => Y < other.Bottom && other.Y < Bottom;

    public bool Intersects(DisplayRect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    public DisplayRect Offset(int dx, int dy) => this with { X = X + dx, Y = Y + dy };
}

/// <summary>
/// Pure desktop-layout helpers. Windows defines the primary display as the one whose
/// top-left corner is at (0, 0), so changing the primary display means translating every
/// display so the new primary lands on the origin.
/// </summary>
public static class LayoutMath
{
    /// <summary>Moves all rectangles so that <paramref name="primaryIndex"/> sits at (0, 0).</summary>
    public static DisplayRect[] TranslateToPrimary(IReadOnlyList<DisplayRect> rects, int primaryIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(primaryIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(primaryIndex, rects.Count);

        int dx = -rects[primaryIndex].X;
        int dy = -rects[primaryIndex].Y;
        return rects.Select(r => r.Offset(dx, dy)).ToArray();
    }

    /// <summary>
    /// Picks a sensible new primary when the current one is being turned off:
    /// the display closest to the old origin, preferring larger displays on ties.
    /// </summary>
    public static int ChooseNewPrimary(IReadOnlyList<DisplayRect> rects)
    {
        if (rects.Count == 0)
        {
            return -1;
        }

        int best = 0;
        for (int i = 1; i < rects.Count; i++)
        {
            long dBest = DistanceSquared(rects[best]);
            long dI = DistanceSquared(rects[i]);
            if (dI < dBest || (dI == dBest && Area(rects[i]) > Area(rects[best])))
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>
    /// Removes horizontal gaps that appear after a display in the middle of a row is turned
    /// off, so the mouse can still move between the remaining displays. Only moves displays
    /// horizontally and never moves the display that contains the origin (the primary).
    /// </summary>
    public static DisplayRect[] CloseHorizontalGaps(IReadOnlyList<DisplayRect> rects)
    {
        var result = rects.ToArray();
        if (result.Length < 2)
        {
            return result;
        }

        var finalized = new HashSet<int>();
        for (int i = 0; i < result.Length; i++)
        {
            if (result[i].ContainsOrigin || result[i].X == 0)
            {
                finalized.Add(i);
            }
        }

        if (finalized.Count == 0)
        {
            return result;
        }

        // Right side: left-most first, pull each display left until it touches a neighbour.
        foreach (int i in Enumerable.Range(0, result.Length).Where(i => !finalized.Contains(i) && result[i].X > 0).OrderBy(i => result[i].X).ToList())
        {
            var r = result[i];
            var left = finalized.Select(f => result[f]).Where(f => f.X < r.X).ToList();
            var neighbours = left.Where(f => f.OverlapsVertically(r)).ToList();
            var pool = neighbours.Count > 0 ? neighbours : left;
            if (pool.Count > 0)
            {
                int edge = pool.Max(f => f.Right);
                if (r.X > edge)
                {
                    result[i] = r with { X = edge };
                }
            }

            finalized.Add(i);
        }

        // Left side: right-most first, push each display right until it touches a neighbour.
        foreach (int i in Enumerable.Range(0, result.Length).Where(i => !finalized.Contains(i)).OrderByDescending(i => result[i].Right).ToList())
        {
            var r = result[i];
            var right = finalized.Select(f => result[f]).Where(f => f.Right > r.Right).ToList();
            var neighbours = right.Where(f => f.OverlapsVertically(r)).ToList();
            var pool = neighbours.Count > 0 ? neighbours : right;
            if (pool.Count > 0)
            {
                int edge = pool.Min(f => f.X);
                if (r.Right < edge)
                {
                    result[i] = r with { X = edge - r.Width };
                }
            }

            finalized.Add(i);
        }

        return result;
    }

    /// <summary>
    /// Moves rectangles that overlap an earlier one (in list order) to the right edge of the
    /// layout, top-aligned with the origin. The first rectangle never moves.
    /// </summary>
    public static DisplayRect[] ResolveOverlaps(IReadOnlyList<DisplayRect> rects)
    {
        var result = rects.ToArray();
        for (int i = 1; i < result.Length; i++)
        {
            bool overlaps = false;
            for (int j = 0; j < i; j++)
            {
                if (result[i].Intersects(result[j]))
                {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps)
            {
                int edge = result.Take(i).Max(r => r.Right);
                result[i] = result[i] with { X = edge, Y = 0 };
            }
        }

        return result;
    }

    /// <summary>Right edge of the layout (0 when empty).</summary>
    public static int RightEdge(IEnumerable<DisplayRect> rects) => rects.Select(r => r.Right).DefaultIfEmpty(0).Max();

    /// <summary>True if any two rectangles overlap (Windows rejects overlapping extended layouts).</summary>
    public static bool HasOverlaps(IReadOnlyList<DisplayRect> rects)
    {
        for (int i = 0; i < rects.Count; i++)
        {
            for (int j = i + 1; j < rects.Count; j++)
            {
                if (rects[i].Intersects(rects[j]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static long DistanceSquared(DisplayRect r) => ((long)r.X * r.X) + ((long)r.Y * r.Y);

    private static long Area(DisplayRect r) => (long)r.Width * r.Height;
}
