using System.Globalization;
using ScottPlot;

namespace Mc3000Recharged.App.Charts;

/// <summary>Labels a horizontal axis with round times of day, and with the date at midnight.</summary>
/// <param name="clock">Knows the time zone.</param>
/// <param name="culture">Decides on the format.</param>
internal sealed class ClockTicks(ChartClock clock, CultureInfo culture) : ITickGenerator
{
    #region Constants

    /// <summary>Between the middles of two labels. When the clocks are changed, two of them can be closer together than usual.</summary>
    private const double MinimumDistance = 60;

    private const int DefaultMaximumCount = 100;

    #endregion

    #region Properties

    public Tick[] Ticks { get; private set; } = [];

    public int MaxTickCount { get; set; } = DefaultMaximumCount;

    #endregion

    #region Public Methods

    public void Regenerate(CoordinateRange range, Edge edge, PixelLength size, Paint paint, LabelStyle labelStyle)
    {
        var secondsPerPixel = range.Span / Math.Max(1, size.Length);
        var step = TimeSpan.FromSeconds(TimeTicks.FindStep(secondsPerPixel));
        var ticks = new List<Tick>();

        foreach (var (seconds, time) in FindTimes(range, step).OrderBy(tick => tick.Seconds).Take(MaxTickCount))
        {
            if (ticks.Count == 0 || seconds - ticks[^1].Position >= MinimumDistance * secondsPerPixel)
            {
                ticks.Add(new Tick(seconds, Format(time, step)));
            }
        }

        Ticks = [.. ticks];
    }

    #endregion

    #region Private Methods

    private IEnumerable<(double Seconds, DateTime Time)> FindTimes(CoordinateRange range, TimeSpan step)
    {
        const double tolerance = 1e-6;
        var start = clock.GetTime(range.Min);
        var end = clock.GetTime(range.Max);

        // If the clocks are changed in between, there can be times of day that are outside of both ends.
        var change = (end.Offset - start.Offset).Duration();
        var first = (start.DateTime < end.DateTime ? start.DateTime : end.DateTime) - change;
        var last = (start.DateTime > end.DateTime ? start.DateTime : end.DateTime) + change;

        for (var time = new DateTime(first.Ticks / step.Ticks * step.Ticks); time <= last; time += step)
        {
            foreach (var seconds in clock.Find(time).Where(seconds => seconds >= range.Min - tolerance && seconds <= range.Max + tolerance))
            {
                yield return (seconds, time);
            }
        }
    }

    private string Format(DateTime time, TimeSpan step)
    {
        if (time.TimeOfDay == TimeSpan.Zero)
        {
            return ChartClock.FormatDay(time, culture);
        }

        return time.ToString(step < TimeSpan.FromMinutes(1) ? "T" : "t", culture);
    }

    #endregion
}
