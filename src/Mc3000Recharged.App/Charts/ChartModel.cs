using Avalonia;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>What the large chart shows, and how the user zooms and moves it. It does not know anything about drawing.</summary>
internal sealed class ChartModel
{
    #region Fields

    private readonly TimeProvider _clock;
    private readonly long _clockStart;
    private readonly TimeView _time = new();
    private readonly LiveMotion _live = new();
    private readonly Dictionary<Quantity, ValueScale> _scales =
        QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => new ValueScale(quantity));

    private readonly Dictionary<Quantity, RangeMotion> _ranges =
        QuantityExtensions.Each.ToDictionary(quantity => quantity, _ => new RangeMotion());

    /// <summary>The quantities whose axes are already visible, so that they can move.</summary>
    private readonly HashSet<Quantity> _shown = [];

    /// <summary>The time at the left edge when the user began to move the chart.</summary>
    private double _moveStart;

    #endregion

    #region Events

    /// <summary>Raised if the chart may have to be drawn again.</summary>
    internal event EventHandler? Changed;

    #endregion

    #region Properties

    /// <summary>The readings to show. Another slot is always shown from the beginning.</summary>
    internal SlotHistory History
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field.Changed -= OnHistoryChanged;
            field = value;
            field.Changed += OnHistoryChanged;
            _live.Show(value);
            _shown.Clear();
            ApplyTemperatureUnit();
            Reset();
        }
    } = new();

    internal Quantity Quantities
    {
        get;
        set
        {
            field = value;
            RaiseChanged();
        }
    } = Quantity.All;

    /// <summary>The longest time to show, or null for everything.</summary>
    internal TimeSpan? Range
    {
        get => _time.Range;
        set
        {
            if (_time.Range != value)
            {
                _time.Range = value;
                RaiseChanged();
            }
        }
    }

    /// <summary>
    /// True if the chart moves on with each reading. It is no longer live if the user leaves the latest reading, and becomes live again
    /// as soon as they move back to it.
    /// </summary>
    internal bool IsLive
    {
        get => _time.IsLive;
        set
        {
            if (_time.IsLive != value)
            {
                _time.IsLive = value;
                RaiseChanged();
            }
        }
    }

    internal ChartTexts Texts
    {
        get;
        set
        {
            field = value;
            RaiseChanged();
        }
    }

    /// <summary>False to show every reading at once, for example because nobody can see the chart.</summary>
    internal bool IsAnimated
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _live.Show(History);
            }
        }
    }

    /// <summary>False if the user has zoomed or moved anything.</summary>
    internal bool IsAutomatic => _time.IsAutomatic && _scales.Values.All(scale => scale.IsAutomatic);

    /// <summary>The time for all movements.</summary>
    private TimeSpan Now => _clock.GetElapsedTime(_clockStart);

    private IEnumerable<Quantity> Visible => QuantityExtensions.Each.Where(quantity => Quantities.HasFlag(quantity));

    #endregion

    #region Constructors

    /// <param name="texts">The current language.</param>
    /// <param name="clock">Supplies the time for all movements. Null for the one of the system.</param>
    internal ChartModel(ChartTexts texts, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _clockStart = _clock.GetTimestamp();
        Texts = texts;
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns what to draw now.</summary>
    internal ChartFrame CreateFrame(Size size, ChartColors colors)
    {
        lock (History.Sync)
        {
            if (IsAnimated)
            {
                _live.Advance(Now);
            }
            else
            {
                _live.Show(History);
            }

            _time.Latest = _live.Head;
            FitScales();
            var plotWidth = Math.Max(1, ChartFrame.GetPlotWidth(size, Visible));
            var end = CurveReducer.MaximumBlockWidth * _time.Span / plotWidth;

            return new ChartFrame(
                size,
                History,
                _time.Start,
                _time.End,
                Visible.ToDictionary(quantity => quantity, quantity => _ranges[quantity].Range),
                _scales[Quantity.Temperature].TemperatureUnit,
                _live.Head,
                _live.Count,
                _live.PreviousCount,
                _live.Blend,
                Visible.ToDictionary(quantity => quantity, quantity => GetLatestValue(quantity, end)),
                colors,
                Texts);
        }
    }

    /// <summary>
    /// Returns how long the chart can stay as it is until something has visibly moved. Null if nothing moves before the next reading.
    /// </summary>
    /// <param name="frame">What is drawn now.</param>
    /// <param name="step">The smallest visible movement in pixels.</param>
    internal TimeSpan? GetDelay(ChartFrame frame, double step)
    {
        if (_ranges.Any(range => _shown.Contains(range.Key) && range.Value.IsRunning))
        {
            return TimeSpan.Zero;
        }

        // The curves may also grow outside of the visible part.
        if (!_live.IsRunning || !frame.IsDrawable || frame.End < _live.Head)
        {
            return null;
        }

        var distance = _live.Distance / (frame.End - frame.Start) * frame.Plot.Width;

        if (_live.Blend < 1)
        {
            distance = Visible.Select(quantity => GetRise(frame, quantity)).Append(distance).Max();
        }

        return distance < step ? null : _live.Duration * (step / distance);
    }

    /// <summary>Returns the values at a point, or null if it is outside of the axes.</summary>
    internal ChartReadout? Read(ChartFrame frame, Point pointer)
    {
        if (!frame.IsDrawable || !frame.Plot.Contains(pointer) || !History.HasValues)
        {
            return null;
        }

        var seconds = frame.GetSeconds(pointer.X);
        var tolerance = (frame.End - frame.Start) / frame.Plot.Width / 2;

        lock (History.Sync)
        {
            return new ChartReadout(
                pointer,
                TimeTicks.Format(seconds, hasSeconds: true),
                [.. Visible.Select(quantity => (quantity, History.Find(quantity, seconds, tolerance)))],
                History.GetBlockDuration(seconds) is { } duration ? TimeTicks.Format(Math.Ceiling(duration), hasSeconds: true) : null);
        }
    }

    /// <param name="seconds">The time that stays at the same position.</param>
    /// <param name="steps">Positive to show less time, negative to show more.</param>
    internal void Zoom(double seconds, double steps)
    {
        _time.Zoom(seconds, steps);
        RaiseChanged();
    }

    internal void BeginMove()
    {
        _live.Hold(Now);
        _moveStart = _time.Start;
    }

    /// <param name="distance">How far the curves have been moved to the right since the beginning, as a part of the width of the chart.</param>
    internal void Move(double distance)
    {
        _time.MoveTo(_moveStart - (distance * _time.Span));
        RaiseChanged();
    }

    internal void EndMove() => Release();

    /// <param name="quantity">The axis to drag.</param>
    /// <param name="position">Where the axis is held, from 0 at the bottom to 1 at the top.</param>
    internal void BeginDrag(Quantity quantity, double position)
    {
        _live.Hold(Now);
        _scales[quantity].BeginDrag(position);
    }

    /// <param name="quantity">The axis that is dragged.</param>
    /// <param name="position">From 0 at the bottom to 1 at the top. It may be outside of the axis.</param>
    internal void Drag(Quantity quantity, double position)
    {
        _scales[quantity].Drag(position);
        RaiseChanged();
    }

    internal void EndDrag(Quantity quantity)
    {
        _scales[quantity].EndDrag();
        Release();
    }

    /// <summary>Lets one vertical axis follow the values again.</summary>
    internal void ResetAxis(Quantity quantity)
    {
        _scales[quantity].Reset();
        RaiseChanged();
    }

    /// <summary>Shows the whole time range again.</summary>
    internal void ResetTime()
    {
        _time.Reset();
        RaiseChanged();
    }

    internal void Reset()
    {
        foreach (var scale in _scales.Values)
        {
            scale.Reset();
        }

        ResetTime();
    }

    #endregion

    #region Private Methods

    private void Release()
    {
        _live.Release(History, Now);
        RaiseChanged();
    }

    private void FitScales()
    {
        _shown.IntersectWith(Visible);

        if (History.Count > 0)
        {
            FitToValues();
        }

        foreach (var quantity in Visible)
        {
            // An axis follows the mouse at once.
            var scale = _scales[quantity];
            _ranges[quantity].MoveTo(scale.Range, Now, IsAnimated && scale.IsAutomatic && _shown.Contains(quantity));
        }

        if (History.HasValues)
        {
            _shown.UnionWith(Visible);
        }
    }

    private void FitToValues()
    {
        // The curves go on to the readings next to the edges, so those have to fit as well.
        var first = Math.Max(0, History.FindFirst(_time.Start) - 1);
        var last = Math.Min(History.Count - 1, History.FindFirst(_time.End));

        foreach (var quantity in Visible)
        {
            var block = History[quantity].Summarize(first, last);

            if (!block.IsEmpty)
            {
                var scale = _scales[quantity];
                scale.Fit(quantity.ToAxis(block.Lowest, scale.TemperatureUnit), quantity.ToAxis(block.Highest, scale.TemperatureUnit));
            }
        }
    }

    /// <summary>Returns the value at the end of the curve, which is still on its way to the latest reading.</summary>
    /// <param name="quantity">The curve.</param>
    /// <param name="duration">The time that is drawn as one point, in seconds.</param>
    private float GetLatestValue(Quantity quantity, double duration)
    {
        if (_live.Count == 0)
        {
            return float.NaN;
        }

        var (previous, latest) = GetLatestValues(quantity, duration);

        return float.IsNaN(previous) ? latest : float.Lerp(previous, latest, (float)_live.Blend);
    }

    private (float Previous, float Latest) GetLatestValues(Quantity quantity, double duration)
    {
        return (GetValue(_live.PreviousCount), GetValue(_live.Count));

        float GetValue(int count)
        {
            var block = History.SummarizeEnd(quantity, count - 1, duration);

            return block.IsEmpty ? float.NaN : block.Mean;
        }
    }

    /// <summary>Returns the distance between the heights of the last two readings in pixels.</summary>
    private double GetRise(ChartFrame frame, Quantity quantity)
    {
        var area = frame.GetArea(quantity);
        var (previous, latest) = GetLatestValues(quantity, area.GetDuration(CurveReducer.MaximumBlockWidth));
        var rise = Math.Abs(area.GetY(latest) - area.GetY(previous));

        return float.IsNaN(rise) ? 0 : rise;
    }

    /// <summary>Shows the temperature in the unit of the charger, which can be changed there at any time.</summary>
    private void ApplyTemperatureUnit()
    {
        var scale = _scales[Quantity.Temperature];

        if (scale.TemperatureUnit != History.TemperatureUnit)
        {
            scale.TemperatureUnit = History.TemperatureUnit;

            // The old range has another unit, so the axis cannot move to the new one.
            _shown.Remove(Quantity.Temperature);
        }
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        ApplyTemperatureUnit();
        var now = Now;
        _live.MeasureInterval(now);

        if (IsAnimated)
        {
            _live.Follow(History, now);
        }

        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    #endregion
}
