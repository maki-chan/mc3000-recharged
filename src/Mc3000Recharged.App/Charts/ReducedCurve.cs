using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>The points of a curve in pixels, from left to right.</summary>
/// <param name="Parts">Several ones if there are gaps. Each of them has at least one point.</param>
internal sealed record ReducedCurve(IReadOnlyList<IReadOnlyList<SKPoint>> Parts)
{
    #region Properties

    /// <summary>The length of the drawn line in pixels.</summary>
    internal float Length => Parts.Sum(part => part.Zip(part.Skip(1), SKPoint.Distance).Sum());

    internal SKPoint? End => Parts.Count > 0 ? Parts[^1][^1] : null;

    #endregion

    #region Internal Methods

    /// <summary>Returns the height of the curve at a horizontal position, or null if there is nothing.</summary>
    internal float? FindY(float x)
    {
        foreach (var part in Parts)
        {
            for (var index = 1; index < part.Count; index++)
            {
                var (first, second) = (part[index - 1], part[index]);

                if (x >= first.X && x <= second.X)
                {
                    return Interpolate(first, second, x).Y;
                }
            }
        }

        return null;
    }

    /// <summary>Returns the distance between a point and the curve in pixels, or infinity if it is more than a maximum.</summary>
    internal float GetDistance(SKPoint point, float maximum)
    {
        var nearest = float.PositiveInfinity;

        foreach (var part in Parts)
        {
            for (var index = 0; index < part.Count && part[Math.Max(0, index - 1)].X <= point.X + maximum; index++)
            {
                if (part[index].X >= point.X - maximum)
                {
                    nearest = Math.Min(nearest, GetDistance(part[Math.Max(0, index - 1)], part[index], point));
                }
            }
        }

        return nearest <= maximum ? nearest : float.PositiveInfinity;
    }

    /// <summary>Cuts off everything outside of the two positions.</summary>
    internal ReducedCurve Trim(float left, float right) => new([.. Parts.Select(part => Trim(part, left, right)).Where(part => part.Count > 0)]);

    /// <summary>
    /// Returns the curve on its way from an earlier one with fewer readings. Only the last part can be different, because a new reading
    /// also changes a little how the ones before it are smoothed.
    /// </summary>
    /// <param name="previous">The earlier curve, for the same axes.</param>
    /// <param name="progress">From 0 for the heights of the earlier curve to 1 for those of this one.</param>
    internal ReducedCurve BlendFrom(ReducedCurve previous, float progress)
    {
        if (Parts.Count == 0 || Parts.Count != previous.Parts.Count)
        {
            return this;
        }

        return new ReducedCurve([.. Parts.SkipLast(1), Blend(previous.Parts[^1], Parts[^1], progress)]);
    }

    #endregion

    #region Private Methods

    private static List<SKPoint> Blend(IReadOnlyList<SKPoint> from, IReadOnlyList<SKPoint> to, float progress)
    {
        var same = 0;

        while (same < Math.Min(from.Count, to.Count) && from[same] == to[same])
        {
            same++;
        }

        // Every bend of both curves needs a point.
        var result = new List<SKPoint>(to.Count + from.Count - same);
        result.AddRange(to.Take(same));
        var next = same;

        foreach (var point in to.Skip(same))
        {
            while (next < from.Count && from[next].X < point.X)
            {
                var old = from[next++];
                result.Add(new SKPoint(old.X, float.Lerp(old.Y, FindHeight(to, old.X), progress)));
            }

            result.Add(new SKPoint(point.X, float.Lerp(FindHeight(from, point.X), point.Y, progress)));
        }

        return result;
    }

    /// <summary>Returns the height at a position. Before the first and after the last point, the curve goes on horizontally.</summary>
    private static float FindHeight(IReadOnlyList<SKPoint> part, float x)
    {
        var low = 0;
        var high = part.Count;

        while (low < high)
        {
            var middle = low + ((high - low) / 2);

            if (part[middle].X <= x)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        if (low == 0)
        {
            return part[0].Y;
        }

        return low == part.Count ? part[^1].Y : Interpolate(part[low - 1], part[low], x).Y;
    }

    private static List<SKPoint> Trim(IReadOnlyList<SKPoint> part, float left, float right)
    {
        var result = new List<SKPoint>(part.Count);

        for (var index = 0; index < part.Count; index++)
        {
            var point = part[index];

            if (index > 0 && part[index - 1] is var previous)
            {
                AddCrossing(result, previous, point, left);
                AddCrossing(result, previous, point, right);
            }

            if (point.X >= left && point.X <= right)
            {
                result.Add(point);
            }
        }

        return result;
    }

    private static void AddCrossing(List<SKPoint> points, SKPoint first, SKPoint second, float x)
    {
        if (first.X < x && second.X > x)
        {
            points.Add(Interpolate(first, second, x));
        }
    }

    /// <summary>Returns the distance between a point and a straight line, which may also be a single point.</summary>
    private static float GetDistance(SKPoint start, SKPoint end, SKPoint point)
    {
        var (line, offset) = (end - start, point - start);
        var position = line.LengthSquared > 0 ? Math.Clamp(((offset.X * line.X) + (offset.Y * line.Y)) / line.LengthSquared, 0, 1) : 0;

        return SKPoint.Distance(point, new SKPoint(start.X + (line.X * position), start.Y + (line.Y * position)));
    }

    private static SKPoint Interpolate(SKPoint first, SKPoint second, float x)
    {
        var width = second.X - first.X;

        return new SKPoint(x, width > 0 ? float.Lerp(first.Y, second.Y, (x - first.X) / width) : second.Y);
    }

    #endregion
}
