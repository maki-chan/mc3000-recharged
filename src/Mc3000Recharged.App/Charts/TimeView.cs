namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Decides which time the chart shows, in seconds since the first reading. At first, that is the whole selected range, and it moves
/// on with each reading. The user can zoom in and move back, but never beyond the readings.
/// </summary>
internal sealed class TimeView
{
    #region Constants

    private const double ZoomStep = 1.25;
    private const double MinimumSpan = 30;

    #endregion

    #region Fields

    /// <summary>Null as long as the whole range is visible.</summary>
    private double? _span;

    /// <summary>Null as long as the latest reading stays visible.</summary>
    private double? _start;

    #endregion

    #region Properties

    /// <summary>The time of the latest reading.</summary>
    internal double Latest { get; set; }

    /// <summary>The longest time to show, or null for everything.</summary>
    internal TimeSpan? Range { get; set; }

    internal double Span => Math.Min(_span ?? MaximumSpan, MaximumSpan);

    internal double Start => Math.Min(_start ?? LastStart, LastStart);

    internal double End => Start + Span;

    internal bool IsAutomatic => _span is null && _start is null;

    private double MaximumSpan => Range?.TotalSeconds ?? Math.Max(Latest, MinimumSpan);

    /// <summary>With this start, the latest reading is at the right edge. It is 0 as long as there are too few readings for that.</summary>
    private double LastStart => Math.Max(0, Latest - Span);

    #endregion

    #region Internal Methods

    /// <param name="seconds">The time that stays at the same position.</param>
    /// <param name="steps">Positive to show less time, negative to show more.</param>
    internal void Zoom(double seconds, double steps)
    {
        var position = (seconds - Start) / Span;
        var span = Math.Max(Span * Math.Pow(ZoomStep, -steps), Math.Min(MinimumSpan, MaximumSpan));
        _span = span < MaximumSpan ? span : null;
        MoveTo(seconds - (position * Span));
    }

    internal void MoveTo(double start) => _start = start < LastStart ? Math.Max(0, start) : null;

    internal void Reset()
    {
        _span = null;
        _start = null;
    }

    #endregion
}
