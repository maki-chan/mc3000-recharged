using Avalonia;

namespace Mc3000Recharged.App.Charts;

/// <summary>The averaged voltage of one slot, ready to be drawn.</summary>
/// <param name="Points">
/// At least two points in the order of their time, with the seconds as X and the millivolts as Y. The first ones may be before
/// the view, so that the curve can leave the chart smoothly at the left edge.
/// </param>
/// <param name="View">The part to show.</param>
/// <param name="Range">The selected time range, or null for everything.</param>
internal sealed record VoltageCurve(IReadOnlyList<Point> Points, CurveView View, TimeSpan? Range)
{
    #region Internal Methods

    /// <summary>Returns the visible part of the curve. See <see cref="CurveView.GetPosition"/> for the coordinates.</summary>
    internal IReadOnlyList<Point> GetPositions(CurveView view)
    {
        var positions = new List<Point>(Points.Count);

        for (var index = 1; index < Points.Count; index++)
        {
            var from = Points[index - 1];
            var to = Points[index];

            if (to.X <= view.Start || from.X >= view.Tip)
            {
                continue;
            }

            if (positions.Count == 0)
            {
                positions.Add(view.GetPosition(GetPointBetween(from, to, Math.Max(from.X, view.Start))));
            }

            positions.Add(view.GetPosition(GetPointBetween(from, to, Math.Min(to.X, view.Tip))));
        }

        return positions;
    }

    #endregion

    #region Private Methods

    private static Point GetPointBetween(Point from, Point to, double x) => from + ((to - from) * ((x - from.X) / (to.X - from.X)));

    #endregion
}
