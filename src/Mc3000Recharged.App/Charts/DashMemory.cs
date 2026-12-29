using Mc3000Recharged.App.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Keeps the dashes at the same places of a curve while it moves. They follow its length, which is only known for the visible part. So
/// they would all slip along the curve whenever a steep piece of it leaves the picture at the left edge.
/// </summary>
internal sealed class DashMemory
{
    #region Fields

    private ChartFrame? _frame;
    private Dictionary<(ChartSlot Slot, Quantity Quantity), float[]> _offsets = [];

    #endregion

    #region Internal Methods

    /// <summary>
    /// Calculates the offsets for the next frame, so that the dashes in the middle of each part stay where they are.
    /// </summary>
    internal void Follow(ChartFrame frame, IEnumerable<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        var offsets = curves
            .Where(curve => frame.GetDashes(curve.Quantity).Count > 0)
            .ToDictionary(curve => curve, curve => frame.Reduce(curve.Slot, curve.Quantity).Parts.Select(part => FindOffset(frame, curve, part)).ToArray());
        (_frame, _offsets) = (frame, offsets);
    }

    /// <summary>Returns how much of the pattern has already passed at the beginning of each part of a curve. Empty for a solid one.</summary>
    internal IReadOnlyList<float> GetOffsets(ChartSlot slot, Quantity quantity) => _offsets.GetValueOrDefault((slot, quantity)) ?? [];

    #endregion

    #region Private Methods

    private float FindOffset(ChartFrame frame, (ChartSlot Slot, Quantity Quantity) curve, IReadOnlyList<SKPoint> part)
    {
        var total = curve.Quantity.Dashes.Sum();

        if (_frame is { } before && _offsets.TryGetValue(curve, out var offsets))
        {
            var (start, end) = (frame.GetSeconds(part[0].X), frame.GetSeconds(part[^1].X));
            var parts = before.Reduce(curve.Slot, curve.Quantity).Parts;

            for (var index = 0; index < parts.Count; index++)
            {
                var first = Math.Max(start, before.GetSeconds(parts[index][0].X));
                var last = Math.Min(end, before.GetSeconds(parts[index][^1].X));

                if (first < last)
                {
                    var middle = (first + last) / 2;
                    var passed = offsets[index] + GetLength(parts[index], before.GetX(middle)) - GetLength(part, frame.GetX(middle));

                    return (float)(passed - (Math.Floor(passed / total) * total));
                }
            }
        }

        return 0;
    }

    /// <summary>Returns the length of a curve from its beginning to a horizontal position.</summary>
    private static double GetLength(IReadOnlyList<SKPoint> part, double x)
    {
        var length = 0d;

        for (var index = 1; index < part.Count; index++)
        {
            var (first, second) = (part[index - 1], part[index]);

            if (second.X >= x)
            {
                var width = second.X - first.X;

                return length + (width > 0 ? SKPoint.Distance(first, second) * (x - first.X) / width : 0);
            }

            length += SKPoint.Distance(first, second);
        }

        return length;
    }

    #endregion
}
