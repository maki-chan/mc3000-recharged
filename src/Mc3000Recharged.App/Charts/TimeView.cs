namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Decides which time the chart shows, in seconds since the first reading. At first, that is the whole selected range, and it moves
/// on with each reading. The user can zoom in, move back and hold the view, but never go beyond the readings.
/// </summary>
internal sealed class TimeView
{
    #region Constants

    private const double ZoomStep = 1.25;
    private const double MinimumSpan = 30;

    /// <summary>Zooming this close to the latest reading brings it to the right edge. As a part of the visible time.</summary>
    private const double LiveTolerance = 0.05;

    #endregion

    #region Fields

    /// <summary>Null as long as the user has not zoomed in.</summary>
    private double? _span;

    /// <summary>Null as long as the view follows the latest reading.</summary>
    private double? _start;

    /// <summary>The visible time when the view was held. Without a limit, the whole range would go on growing.</summary>
    private double? _heldSpan;

    /// <summary>True if the user has switched the live view off, and not only left it by zooming in or moving back.</summary>
    private bool _isSwitchedOff;

    #endregion

    #region Properties

    /// <summary>The time of the latest reading.</summary>
    internal double Latest { get; set; }

    /// <summary>The longest time to show, or null for everything. Another one shows its whole range. A held view keeps its end.</summary>
    internal TimeSpan? Range
    {
        get;
        set
        {
            var end = Math.Min(End, Latest);
            field = value;
            _span = null;
            _heldSpan = null;

            if (!IsLive)
            {
                _heldSpan = value?.TotalSeconds ?? Math.Max(end, MinimumSpan);
                _start = Math.Max(0, end - Span);
            }
        }
    }

    /// <summary>True if the view moves on with each reading. Switching it on keeps the visible time.</summary>
    internal bool IsLive
    {
        get => _start is null;
        set
        {
            if (value == IsLive)
            {
                return;
            }

            _heldSpan = value ? null : Span;
            _start = value ? null : Start;
            _isSwitchedOff = !value;
        }
    }

    internal double Span => Math.Min(_span ?? _heldSpan ?? MaximumSpan, MaximumSpan);

    internal double Start => Math.Min(_start ?? LastStart, LastStart);

    internal double End => Start + Span;

    internal bool IsAutomatic => _span is null && IsLive;

    private double MaximumSpan => Range?.TotalSeconds ?? Math.Max(Latest, MinimumSpan);

    /// <summary>With this start, the latest reading is at the right edge. It is 0 as long as there are too few readings for that.</summary>
    private double LastStart => Math.Max(0, Latest - Span);

    #endregion

    #region Internal Methods

    /// <param name="seconds">The time that stays at the same position.</param>
    /// <param name="steps">Positive to show less time, negative to show more.</param>
    internal void Zoom(double seconds, double steps)
    {
        var staysLive = IsLive && seconds >= Latest - (LiveTolerance * Span);
        var position = (seconds - Start) / Span;
        var span = Math.Max(Span * Math.Pow(ZoomStep, -steps), Math.Min(MinimumSpan, MaximumSpan));
        _span = span < MaximumSpan ? span : null;
        _heldSpan = null;
        var start = Math.Clamp(seconds - (position * Span), 0, LastStart);

        if (_isSwitchedOff)
        {
            _start = start;
            _heldSpan = Span;
        }
        else
        {
            // There are new readings since the user has zoomed in, so zooming out ends a little before the latest one.
            var tolerance = steps < 0 ? LiveTolerance * Span : 0;
            _start = staysLive || start >= LastStart - tolerance ? null : start;
        }
    }

    /// <summary>Moves the view. At the latest reading, it becomes live again.</summary>
    internal void MoveTo(double start)
    {
        var target = Math.Clamp(start, 0, LastStart);

        // Also if there is nothing to move, because all readings are visible.
        if (target.Equals(Start))
        {
            return;
        }

        // The view must not become wider while the user moves it.
        _span ??= _heldSpan < MaximumSpan ? _heldSpan : null;

        if (target < LastStart)
        {
            _start = target;
        }
        else
        {
            IsLive = true;
        }
    }

    internal void Reset()
    {
        _span = null;
        IsLive = true;
    }

    #endregion
}
