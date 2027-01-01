using System.Globalization;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Turns the time of a chart into the time of day. The curves always go on evenly, also when the clocks are changed: then, an hour
/// appears twice or is missing.
/// </summary>
/// <param name="Start">The moment that is 0 in the chart.</param>
/// <param name="Zone">Where the user is.</param>
internal sealed record ChartClock(DateTimeOffset Start, TimeZoneInfo Zone)
{
    #region Internal Methods

    /// <param name="seconds">The time in the chart.</param>
    internal DateTimeOffset GetTime(double seconds) => TimeZoneInfo.ConvertTime(Start.AddSeconds(seconds), Zone);

    /// <summary>
    /// Returns when a clock on the wall shows this time, in seconds since the start. That happens twice in the hour that is repeated in
    /// autumn, and never in the one that is skipped in spring.
    /// </summary>
    internal IEnumerable<double> Find(DateTime time)
    {
        if (Zone.IsInvalidTime(time))
        {
            return [];
        }

        var offsets = Zone.IsAmbiguousTime(time) ? Zone.GetAmbiguousTimeOffsets(time) : [Zone.GetUtcOffset(time)];

        return offsets.Select(offset => (new DateTimeOffset(time, offset) - Start).TotalSeconds);
    }

    /// <summary>Returns the date and the time, for example "Oct 31, 2:15:00 AM".</summary>
    internal string Format(double seconds, CultureInfo culture)
    {
        // Without rounding, a position between two readings could show one second less than the time since the start.
        var time = GetTime(Math.Round(seconds));

        return $"{FormatDay(time.DateTime, culture)}, {time.ToString("T", culture)}";
    }

    /// <summary>Returns a date without its year, for example "Oct 31".</summary>
    internal static string FormatDay(DateTime time, CultureInfo culture)
    {
        return time.ToString(culture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal), culture);
    }

    #endregion
}
