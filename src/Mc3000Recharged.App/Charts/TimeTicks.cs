using ScottPlot;

namespace Mc3000Recharged.App.Charts;

/// <summary>Labels a horizontal axis in seconds with round times, such as 0:30 or 1:05:20.</summary>
internal sealed class TimeTicks : ITickGenerator
{
    #region Constants

    private const double MinimumDistance = 72;
    private const int SecondsPerMinute = 60;
    private const int DefaultMaximumCount = 100;

    #endregion

    #region Fields

    /// <summary>From one second to four weeks.</summary>
    private static readonly int[] Steps =
        [1, 2, 5, 10, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 10800, 21600, 43200, 86400, 172800, 604800, 1209600, 2419200];

    #endregion

    #region Properties

    public Tick[] Ticks { get; private set; } = [];

    public int MaxTickCount { get; set; } = DefaultMaximumCount;

    #endregion

    #region Public Methods

    public void Regenerate(CoordinateRange range, Edge edge, PixelLength size, Paint paint, LabelStyle labelStyle)
    {
        const double tolerance = 1e-6;
        var step = FindStep(range.Span / Math.Max(1, size.Length));
        var first = (long)Math.Ceiling((range.Min / step) - tolerance);
        var count = (int)Math.Min(MaxTickCount, Math.Floor((range.Max / step) + tolerance) - first + 1);
        Ticks = [.. Enumerable.Range(0, Math.Max(0, count)).Select(index => CreateTick((first + index) * step, step < SecondsPerMinute))];
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns the shortest round time between two labels that leaves enough room for them, in seconds.</summary>
    internal static int FindStep(double secondsPerPixel)
    {
        return Steps.FirstOrDefault(step => step >= secondsPerPixel * MinimumDistance, Steps[^1]);
    }

    /// <summary>Returns the time in the same way as the run time of a slot, which does not depend on the language.</summary>
    internal static string Format(double seconds, bool hasSeconds)
    {
        var time = TimeSpan.FromSeconds(Math.Round(seconds));
        var minutes = FormattableString.Invariant($"{(int)time.TotalHours}:{time.Minutes:00}");

        return hasSeconds ? FormattableString.Invariant($"{minutes}:{time.Seconds:00}") : minutes;
    }

    #endregion

    #region Private Methods

    private static Tick CreateTick(long seconds, bool hasSeconds) => new(seconds, Format(seconds, hasSeconds));

    #endregion
}
