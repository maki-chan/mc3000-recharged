using Avalonia;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>What the large chart shows, and how the user zooms and moves it. It does not know anything about drawing.</summary>
internal sealed class ChartModel
{
    #region Constants

    /// <summary>In a narrow chart, the curves still get this part of its width, even if the names do not fit behind them then.</summary>
    private const double MinimumCurveWidth = 0.5;

    #endregion

    #region Fields

    private readonly TimeProvider _clock;
    private readonly long _clockStart;
    private readonly TimeView _time = new();

    /// <summary>The motion of each slot that was visible before, because it knows how often there are new readings.</summary>
    private readonly Dictionary<SlotHistory, LiveMotion> _motions = [];

    private readonly Dictionary<Quantity, ValueScale> _scales =
        QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => new ValueScale(quantity));

    private readonly Dictionary<Quantity, RangeMotion> _ranges =
        QuantityExtensions.Each.ToDictionary(quantity => quantity, _ => new RangeMotion());

    /// <summary>The quantities whose axes are already visible, so that they can move.</summary>
    private readonly HashSet<Quantity> _shown = [];

    /// <summary>The time at the left edge when the user began to move the chart.</summary>
    private double _moveStart;

    /// <summary>The time between both edges of the chart in the latest frame, including the room for the names.</summary>
    private double _shownSpan;

    #endregion

    #region Events

    /// <summary>Raised if the chart may have to be drawn again.</summary>
    internal event EventHandler? Changed;

    #endregion

    #region Properties

    /// <summary>The slots whose curves are visible.</summary>
    internal IReadOnlyList<ChartSlot> Slots { get; private set; } = [];

    /// <summary>True if there can be curves of several slots.</summary>
    internal bool IsForSeveralSlots
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                RaiseChanged();
            }
        }
    }

    /// <summary>Shows the time of day instead of the time since the start, or null. Only makes sense if all curves have the same start.</summary>
    internal ChartClock? Clock
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                RaiseChanged();
            }
        }
    }

    /// <summary>
    /// True if several slots in a common field always have their names next to their curves. The chart then leaves room for them behind
    /// the latest reading. Otherwise, they are only visible as long as there is enough room.
    /// </summary>
    internal bool KeepsSlotNames { get; init; }

    /// <summary>
    /// True if all curves of a slot have its color. Otherwise, each quantity has its own color, because there is only one slot in each
    /// field.
    /// </summary>
    internal bool HasSlotColors => IsForSeveralSlots && Layout != ChartLayout.BySlot;

    /// <summary>The curves that stand out from the others, or null.</summary>
    internal ChartHighlight? Highlight
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                RaiseChanged();
            }
        }
    }

    /// <summary>False if there was never a battery in any of the visible slots.</summary>
    internal bool HasValues => Slots.Any(slot => slot.History.HasValues);

    internal Quantity Quantities
    {
        get;
        set
        {
            field = value;
            RaiseChanged();
        }
    } = Quantity.All;

    /// <summary>Decides which curves share a field.</summary>
    internal ChartLayout Layout
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;

                // The curves are somewhere else at once, so moving their axes would only be confusing.
                _shown.Clear();
                RaiseChanged();
            }
        }
    }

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
                ShowLatest();
            }
        }
    }

    /// <summary>False if the user has zoomed or moved anything.</summary>
    internal bool IsAutomatic => _time.IsAutomatic && _scales.Values.All(scale => scale.IsAutomatic);

    /// <summary>The height that the chart needs at least, or 0 if it can have any.</summary>
    internal double MinimumHeight => Layout == ChartLayout.Mixed ? 0 : ChartGeometry.GetMinimumHeight(Layout, FieldCount);

    private int FieldCount => ChartGeometry.CountFields(Layout, Visible.Count(), Slots.Count(slot => slot.History.HasValues));

    /// <summary>The time for all movements.</summary>
    private TimeSpan Now => _clock.GetElapsedTime(_clockStart);

    private bool HasFixedNames => KeepsSlotNames && Layout == ChartLayout.Mixed && Slots.Count(slot => slot.History.HasValues) > 1;

    private IEnumerable<LiveMotion> Motions => Slots.Select(slot => _motions[slot.History]);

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

    /// <summary>Shows the curves of these slots.</summary>
    /// <param name="slots">The slots, beginning with the most important one.</param>
    /// <param name="keepsView">False to show everything from the beginning again.</param>
    internal void Show(IReadOnlyList<ChartSlot> slots, bool keepsView)
    {
        if (Slots.SequenceEqual(slots))
        {
            return;
        }

        foreach (var slot in Slots.Except(slots))
        {
            slot.History.Changed -= OnHistoryChanged;
        }

        foreach (var slot in slots.Except(Slots))
        {
            slot.History.Changed += OnHistoryChanged;
            _motions.TryAdd(slot.History, new LiveMotion());
            _motions[slot.History].Show(slot.History);
        }

        Slots = slots;

        if (slots.Select(slot => slot.History).Where(history => history.Count > 0).MaxBy(history => history.Latest) is { } latest)
        {
            ApplyTemperatureUnit(latest);
        }

        if (keepsView)
        {
            RaiseChanged();
        }
        else
        {
            _shown.Clear();
            Reset();
        }
    }

    /// <summary>Returns what to draw now.</summary>
    internal ChartFrame CreateFrame(Size size, ChartColors colors)
    {
        if (IsAnimated)
        {
            foreach (var motion in Motions)
            {
                motion.Advance(Now);
            }
        }
        else
        {
            ShowLatest();
        }

        _time.Latest = Motions.Select(motion => motion.Head).DefaultIfEmpty().Max();
        FitScales();
        var plotWidth = Math.Max(1, new ChartGeometry(size, Layout, Visible, []).Plot.Width);
        _shownSpan = _time.Span * GetStretch(plotWidth);
        var end = CurveReducer.MaximumBlockWidth * _shownSpan / plotWidth;

        // Pointing to a slot or a quantity without any curve must not make the others pale.
        var hasHighlight = Slots
            .Where(slot => slot.History.HasValues)
            .Any(slot => Visible.Any(quantity => Highlight?.Contains(slot.Index, quantity) == true));

        return new ChartFrame(
            size,
            [.. Slots.Select(slot => CreateState(slot, end))],
            _time.Start,
            _time.Start + _shownSpan,
            Visible.ToDictionary(quantity => quantity, quantity => _ranges[quantity].Range),
            _scales[Quantity.Temperature].TemperatureUnit,
            HasSlotColors,
            Layout,
            hasHighlight ? Highlight : null,
            colors,
            Texts)
        {
            Clock = Clock,
            HasFixedNames = HasFixedNames,
        };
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

        // Null values do not count.
        return frame.IsDrawable ? Slots.Min(slot => GetDelay(frame, slot, step)) : null;
    }

    /// <summary>Returns the values at a point, or null if it is outside of the axes.</summary>
    internal ChartReadout? Read(ChartFrame frame, Point pointer)
    {
        if (!frame.IsDrawable || !frame.Plot.Contains(pointer) || !HasValues)
        {
            return null;
        }

        var seconds = frame.GetSeconds(pointer.X);
        var tolerance = (frame.End - frame.Start) / frame.Plot.Width / 2;
        var slots = Slots.Where(slot => slot.History.HasValues).ToArray();

        return new ChartReadout(
            pointer,
            TimeTicks.Format(seconds, hasSeconds: true),
            [.. slots.Select(slot => Read(slot, seconds, tolerance))],
            slots.Max(slot => slot.History.GetBlockDuration(seconds)) is { } duration
                ? TimeTicks.Format(Math.Ceiling(duration), hasSeconds: true)
                : null)
        {
            TimeOfDay = Clock?.Format(seconds, Texts.Culture),
        };
    }

    /// <summary>Returns the latest values of all slots that have any, or those at the right edge if the user holds the chart.</summary>
    internal IReadOnlyList<SlotReadout> ReadEnd(ChartFrame frame)
    {
        return
        [
            .. Slots
                .Where(slot => slot.History.HasValues)
                .Select(slot => Read(slot, IsLive ? slot.History.Latest : Math.Min(frame.End, slot.History.Latest), tolerance: 0)),
        ];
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
        Hold();
        _moveStart = _time.Start;
    }

    /// <param name="distance">How far the curves have been moved to the right since the beginning, as a part of the width of the chart.</param>
    internal void Move(double distance)
    {
        _time.MoveTo(_moveStart - (distance * _shownSpan));
        RaiseChanged();
    }

    internal void EndMove() => Release();

    /// <param name="quantity">The axis to drag.</param>
    /// <param name="position">Where the axis is held, from 0 at the bottom to 1 at the top.</param>
    internal void BeginDrag(Quantity quantity, double position)
    {
        Hold();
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

    /// <summary>Returns how much longer than the visible readings the time axis has to be, so that the names fit behind them.</summary>
    private double GetStretch(double plotWidth)
    {
        if (!HasFixedNames)
        {
            return 1;
        }

        var width = ChartCurves.MeasureNames(Slots.Where(slot => slot.History.HasValues).Select(slot => Texts.SlotNames[slot.Index]));

        return plotWidth / Math.Max(plotWidth * MinimumCurveWidth, plotWidth - width);
    }

    private void ShowLatest()
    {
        foreach (var slot in Slots)
        {
            _motions[slot.History].Show(slot.History);
        }
    }

    private void Hold()
    {
        foreach (var motion in Motions)
        {
            motion.Hold(Now);
        }
    }

    /// <summary>Also for slots that were hidden while the user dragged something.</summary>
    private void Release()
    {
        foreach (var (history, motion) in _motions)
        {
            motion.Release(history, Now);
        }

        RaiseChanged();
    }

    private void FitScales()
    {
        _shown.IntersectWith(Visible);
        var stepCount = FieldCount > 1 ? ValueScale.StackedStepCount : ValueScale.DefaultStepCount;

        foreach (var scale in _scales.Values)
        {
            scale.StepCount = stepCount;
        }

        if (Slots.Any(slot => slot.History.Count > 0))
        {
            FitToValues();
        }

        foreach (var quantity in Visible)
        {
            // An axis follows the mouse at once.
            var scale = _scales[quantity];
            _ranges[quantity].MoveTo(scale.Range, Now, IsAnimated && scale.IsAutomatic && _shown.Contains(quantity));
        }

        if (HasValues)
        {
            _shown.UnionWith(Visible);
        }
    }

    private void FitToValues()
    {
        // The curves go on to the readings next to the edges, so those have to fit as well.
        var parts = Slots
            .Where(slot => slot.History.Count > 0)
            .Select(slot => (
                slot.History,
                First: Math.Max(0, slot.History.FindFirst(_time.Start) - 1),
                Last: Math.Min(slot.History.Count - 1, slot.History.FindFirst(_time.End))))
            .ToArray();

        foreach (var quantity in Visible)
        {
            var blocks = parts
                .Select(part => part.History[quantity].Summarize(part.First, part.Last))
                .Where(block => !block.IsEmpty)
                .ToArray();

            if (blocks.Length > 0)
            {
                var scale = _scales[quantity];
                scale.Fit(
                    quantity.ToAxis(blocks.Min(block => block.Lowest), scale.TemperatureUnit),
                    quantity.ToAxis(blocks.Max(block => block.Highest), scale.TemperatureUnit));
            }
        }
    }

    /// <param name="slot">The slot.</param>
    /// <param name="duration">The time that is drawn as one point, in seconds.</param>
    private ChartSlotState CreateState(ChartSlot slot, double duration)
    {
        var motion = _motions[slot.History];

        return new ChartSlotState(
            slot,
            motion.Head,
            motion.Count,
            motion.PreviousCount,
            motion.Blend,
            Visible.ToDictionary(quantity => quantity, quantity => GetLatestValue(slot, quantity, duration)));
    }

    /// <summary>Returns the value at the end of the curve, which is still on its way to the latest reading.</summary>
    private float GetLatestValue(ChartSlot slot, Quantity quantity, double duration)
    {
        if (_motions[slot.History] is not { Count: > 0 } motion)
        {
            return float.NaN;
        }

        var (previous, latest) = GetLatestValues(slot, quantity, duration);

        return float.IsNaN(previous) ? latest : float.Lerp(previous, latest, (float)motion.Blend);
    }

    private (float Previous, float Latest) GetLatestValues(ChartSlot slot, Quantity quantity, double duration)
    {
        var motion = _motions[slot.History];

        return (GetValue(motion.PreviousCount), GetValue(motion.Count));

        float GetValue(int count)
        {
            var block = slot.History.SummarizeEnd(quantity, count - 1, duration);

            return block.IsEmpty ? float.NaN : block.Mean;
        }
    }

    /// <summary>Returns how long the curves of one slot can stay as they are.</summary>
    private TimeSpan? GetDelay(ChartFrame frame, ChartSlot slot, double step)
    {
        var motion = _motions[slot.History];

        // The curves may also grow outside of the visible part.
        if (!motion.IsRunning || frame.End < motion.Head)
        {
            return null;
        }

        var distance = motion.Distance / (frame.End - frame.Start) * frame.Plot.Width;

        if (motion.Blend < 1)
        {
            distance = Visible.Select(quantity => GetRise(frame, slot, quantity)).Append(distance).Max();
        }

        return distance < step ? null : motion.Duration * (step / distance);
    }

    /// <summary>Returns the distance between the heights of the last two readings in pixels.</summary>
    private double GetRise(ChartFrame frame, ChartSlot slot, Quantity quantity)
    {
        var area = frame.GetArea(slot, quantity);
        var (previous, latest) = GetLatestValues(slot, quantity, area.GetDuration(CurveReducer.MaximumBlockWidth));
        var rise = Math.Abs(area.GetY(latest) - area.GetY(previous));

        return float.IsNaN(rise) ? 0 : rise;
    }

    private SlotReadout Read(ChartSlot slot, double seconds, double tolerance)
    {
        return new SlotReadout(slot, [.. Visible.Select(quantity => (quantity, slot.History.Find(quantity, seconds, tolerance)))]);
    }

    /// <summary>
    /// Shows the temperature in the unit of the charger, which can be changed there at any time. All slots have the same one, so the
    /// latest reading decides.
    /// </summary>
    private void ApplyTemperatureUnit(SlotHistory history)
    {
        var scale = _scales[Quantity.Temperature];

        if (scale.TemperatureUnit != history.TemperatureUnit)
        {
            scale.TemperatureUnit = history.TemperatureUnit;

            // The old range has another unit, so the axis cannot move to the new one.
            _shown.Remove(Quantity.Temperature);
        }
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (sender is not SlotHistory history)
        {
            return;
        }

        ApplyTemperatureUnit(history);
        var now = Now;
        var motion = _motions[history];
        motion.MeasureInterval(now);

        if (IsAnimated)
        {
            motion.Follow(history, now);
        }

        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    #endregion
}
