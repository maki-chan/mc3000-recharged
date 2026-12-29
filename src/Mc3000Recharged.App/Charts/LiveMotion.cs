namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Lets the curves grow evenly although there are only a few readings per second. The end of the curves is on its way to the latest
/// reading until the next one is expected, so it is behind by about the time between two readings. The readings themselves never change.
/// </summary>
internal sealed class LiveMotion
{
    #region Constants

    /// <summary>A little longer than the time between two readings, so that the curves do not stop if the next one is late.</summary>
    private const double DurationFactor = 1.1;

    /// <summary>The heights are ready before the next reading, which begins with the finished curve.</summary>
    private const double BlendFactor = 0.8;

    /// <summary>How much a new distance between two readings changes the expected one.</summary>
    private const double IntervalWeight = 0.3;

    #endregion

    #region Fields

    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>A longer pause is not normal, so the curves do not get slower because of it.</summary>
    private static readonly TimeSpan MaximumInterval = TimeSpan.FromSeconds(1.5);

    /// <summary>The time between two readings.</summary>
    private TimeSpan _interval = TimeSpan.FromSeconds(1);

    private TimeSpan? _lastReading;
    private TimeSpan _startTime;
    private double _from;
    private double _to;
    private bool _isMoving;
    private bool _isHeld;

    #endregion

    #region Properties

    /// <summary>The time in the history up to which the curves are drawn, in seconds.</summary>
    internal double Head { get; private set; }

    /// <summary>The number of rows of the history that were drawn completely before the current movement.</summary>
    internal int PreviousCount { get; private set; }

    /// <summary>The number of rows of the history to draw now.</summary>
    internal int Count { get; private set; }

    /// <summary>From 0, where the curves have the same heights as with the previous readings, to 1.</summary>
    internal double Blend { get; private set; } = 1;

    internal bool IsRunning => _isMoving && !_isHeld;

    /// <summary>The time until the end of the movement.</summary>
    internal TimeSpan Duration => _interval * DurationFactor;

    /// <summary>How far the end of the curves moves altogether, in seconds of the history.</summary>
    internal double Distance => _to - _from;

    #endregion

    #region Internal Methods

    /// <summary>Has to be called for each new reading, even if it is not shown now.</summary>
    /// <param name="time">The current time, from any starting point.</param>
    internal void MeasureInterval(TimeSpan time)
    {
        if (_lastReading is { } last && time - last <= MaximumInterval)
        {
            var interval = time - last < MinimumInterval ? MinimumInterval : time - last;
            _interval += (interval - _interval) * IntervalWeight;
        }

        _lastReading = time;
    }

    /// <summary>Lets the curves grow to the latest reading.</summary>
    internal void Follow(SlotHistory history, TimeSpan time)
    {
        Advance(time);

        if (_isHeld)
        {
            return;
        }

        // Nobody knows what happened in a gap, so nothing moves through it.
        if (Count == 0 || history.LastGap >= Count)
        {
            Show(history);

            return;
        }

        _from = Head;
        _to = history.Latest;
        _startTime = time;
        PreviousCount = Count;
        Count = history.Count;
        _isMoving = _to > _from;
        Blend = _isMoving && Count > PreviousCount ? 0 : 1;
    }

    /// <summary>Shows everything at once.</summary>
    internal void Show(SlotHistory history)
    {
        _isMoving = false;
        Head = _from = _to = history.Latest;
        PreviousCount = Count = history.Count;
        Blend = 1;
    }

    /// <summary>Calculates <see cref="Head"/> and <see cref="Blend"/> for the current time.</summary>
    internal void Advance(TimeSpan time)
    {
        if (!IsRunning)
        {
            return;
        }

        var progress = Math.Clamp((time - _startTime) / Duration, 0, 1);
        _isMoving = progress < 1;
        Head = double.Lerp(_from, _to, progress);
        Blend = Count > PreviousCount ? Math.Min(1, progress * DurationFactor / BlendFactor) : 1;
    }

    /// <summary>Stops the curves while the user drags something.</summary>
    internal void Hold(TimeSpan time)
    {
        Advance(time);
        _isHeld = true;
    }

    /// <summary>Lets the curves catch up.</summary>
    internal void Release(SlotHistory history, TimeSpan time)
    {
        if (!_isHeld)
        {
            return;
        }

        // The time while they were held does not count as progress.
        _isHeld = false;
        _isMoving = false;
        Follow(history, time);
    }

    #endregion
}
