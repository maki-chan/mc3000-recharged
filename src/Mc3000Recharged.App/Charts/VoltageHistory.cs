using Avalonia;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Keeps the voltage of one slot in memory for its small curve, with about one value per second. After two days, the oldest values are
/// averaged, so that a slot never needs more than about 4 MB.
/// </summary>
internal sealed class VoltageHistory
{
    #region Constants

    /// <summary>About one point per pixel of the small curves in the default window.</summary>
    private const int MaximumCurvePoints = 240;

    /// <summary>
    /// The latest values always stay complete. That is more than one day, and enough for the small curves of all shorter time ranges.
    /// </summary>
    private const int CompletePoints = 100_000;

    /// <summary>A smaller range is not stretched to the full height, because the curve would only show noise.</summary>
    private const double MinimumSpanMv = 50;

    #endregion

    #region Fields

    /// <summary>
    /// A bit less than a second, because the standard polling rate gives one value per second. Otherwise, every small delay
    /// would leave out a value.
    /// </summary>
    private static readonly TimeSpan Resolution = TimeSpan.FromSeconds(0.9);

    private readonly List<VoltagePoint> _points = [];

    #endregion

    #region Properties

    internal int Count => _points.Count;

    #endregion

    #region Internal Methods

    /// <summary>
    /// Returns true if the value was kept. Values that follow too soon are left out instead of averaged, because a point that
    /// has already been drawn must not change. The charger averages its measurements anyway.
    /// </summary>
    internal bool Add(DateTimeOffset time, int millivolts)
    {
        if (_points.Count > 0 && time.UtcDateTime - _points[^1].TimeUtc < Resolution)
        {
            return false;
        }

        _points.Add(new VoltagePoint(time.UtcDateTime, millivolts));

        if (_points.Count > 2 * CompletePoints)
        {
            AverageOldPoints();
        }

        return true;
    }

    /// <summary>Returns the curve of the latest time, or null until there are two points.</summary>
    /// <param name="range">The longest time to show, or null for everything.</param>
    internal VoltageCurve? GetCurve(TimeSpan? range)
    {
        if (_points.Count < 2)
        {
            return null;
        }

        var end = GetSeconds(_points[^1]);
        var start = Math.Max(0, end - (range?.TotalSeconds ?? end));
        var points = GetPoints(start, end);

        return new VoltageCurve(points, CreateView(points, start, end), range);
    }

    #endregion

    #region Private Methods

    /// <summary>Turns every two of the older points into one.</summary>
    private void AverageOldPoints()
    {
        // The first point stays, because all times are relative to it.
        var end = _points.Count - CompletePoints;
        var count = 1;

        for (var index = 1; index + 1 < end; index += 2)
        {
            var (older, newer) = (_points[index], _points[index + 1]);
            _points[count++] = new VoltagePoint(
                older.TimeUtc + ((newer.TimeUtc - older.TimeUtc) / 2), (older.Millivolts + newer.Millivolts) / 2);
        }

        _points.RemoveRange(count, end - count);
    }

    private static CurveView CreateView(List<Point> points, double start, double end)
    {
        var lowest = points.Min(point => point.Y);
        var highest = points.Max(point => point.Y);
        var span = Math.Max(highest - lowest, MinimumSpanMv);
        var bottom = ((lowest + highest) / 2) - (span / 2);

        return new CurveView(start, end, bottom, bottom + span, end);
    }

    /// <summary>
    /// Averages the values in columns of equal width if there are too many. The columns stay at the same times when values are
    /// added, because otherwise the whole curve would tremble with every new value.
    /// </summary>
    private List<Point> GetPoints(double start, double end)
    {
        var first = FindLastBefore(start);

        if (_points.Count - first <= MaximumCurvePoints)
        {
            return [.. _points.Skip(first).Select(point => new Point(GetSeconds(point), point.Millivolts))];
        }

        var width = 1.0;

        while ((end - start) / width > MaximumCurvePoints)
        {
            width *= 2;
        }

        // A whole column before the start, so that its average does not change while it leaves the chart.
        first = FindLastBefore((Math.Floor(start / width) - 1) * width);

        // The average of a column lies in its middle. The first value itself makes the curve begin at the left edge.
        var averages = new List<Point>(MaximumCurvePoints) { new(GetSeconds(_points[first]), _points[first].Millivolts) };
        var column = 0.0;
        var count = 0;
        var sum = new Point();

        for (var index = first + 1; index < _points.Count - 1; index++)
        {
            var seconds = GetSeconds(_points[index]);
            var nextColumn = Math.Floor(seconds / width);

            if (nextColumn > column && count > 0)
            {
                averages.Add(sum / count);
                sum = new Point();
                count = 0;
            }

            column = nextColumn;
            sum += new Point(seconds, _points[index].Millivolts);
            count++;
        }

        if (count > 0)
        {
            averages.Add(sum / count);
        }

        // The latest value is exact, because the curve ends with a dot there.
        averages.Add(new Point(end, _points[^1].Millivolts));

        return averages;
    }

    /// <summary>Returns the time since the first point.</summary>
    private double GetSeconds(VoltagePoint point) => (point.TimeUtc - _points[0].TimeUtc).TotalSeconds;

    /// <summary>Returns the index of the last point at or before the time, or 0 if there is none.</summary>
    private int FindLastBefore(double seconds)
    {
        var time = new VoltagePoint(_points[0].TimeUtc.AddSeconds(seconds), 0);
        var index = _points.BinarySearch(time, Comparer<VoltagePoint>.Create((x, y) => x.TimeUtc.CompareTo(y.TimeUtc)));

        return index < 0 ? Math.Max(0, ~index - 1) : index;
    }

    #endregion
}
