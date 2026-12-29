using System.Collections.Concurrent;
using Avalonia;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Everything that is needed to draw a chart once. It never changes, because it is created by the thread of the user interface and
/// drawn by another one. Only the histories grow in the meantime.
/// </summary>
/// <param name="Size">The size of the whole chart, including the axes.</param>
/// <param name="Slots">The slots with their readings, beginning with the most important one.</param>
/// <param name="Start">The time at the left edge in seconds.</param>
/// <param name="End">The time at the right edge in seconds.</param>
/// <param name="Ranges">The axis of each visible quantity, in the unit that is written above it.</param>
/// <param name="TemperatureUnit">The unit of the axis for the temperature. The readings are always in °C.</param>
/// <param name="HasSlotColors">True if all curves of a slot have its color. Otherwise, each quantity has its own color.</param>
/// <param name="HighlightedSlot">The index of the slot that stands out from the others, or null.</param>
/// <param name="Colors">The colors of the current theme.</param>
/// <param name="Texts">The current language.</param>
internal sealed record ChartFrame(
    Size Size,
    IReadOnlyList<ChartSlotState> Slots,
    double Start,
    double End,
    IReadOnlyDictionary<Quantity, AxisRange> Ranges,
    TemperatureUnit TemperatureUnit,
    bool HasSlotColors,
    int? HighlightedSlot,
    ChartColors Colors,
    ChartTexts Texts)
{
    #region Constants

    internal const float AxisWidth = 48;
    internal const float HeaderHeight = 40;
    internal const float TimeAxisHeight = 28;

    /// <summary>Leaves room for one half of the first or last time if there is no axis at this side.</summary>
    private const float MinimumMargin = 24;

    #endregion

    #region Fields

    /// <summary>The axes on each side, beginning with the one next to the curves.</summary>
    internal static readonly IReadOnlyList<Quantity> LeftAxes = [Quantity.Voltage, Quantity.Current];
    internal static readonly IReadOnlyList<Quantity> RightAxes = [Quantity.Capacity, Quantity.Temperature];

    /// <summary>Both threads need the same points.</summary>
    private readonly ConcurrentDictionary<(ChartSlot Slot, Quantity Quantity), ReducedCurve> _curves = new();

    #endregion

    #region Properties

    /// <summary>True if the next frames will have other heights, so that this one only has to look similar.</summary>
    internal bool IsResizing { get; init; }

    /// <summary>The rectangle inside the axes.</summary>
    internal Rect Plot { get; } = GetPlot(Size, Ranges);

    internal bool IsDrawable => Plot is { Width: > 0, Height: > 0 };

    /// <summary>The slots that have any curves.</summary>
    internal IEnumerable<ChartSlot> SlotsWithValues => Slots.Select(state => state.Slot).Where(slot => slot.History.HasValues);

    #endregion

    #region Internal Methods

    /// <summary>Returns where to draw the readings of a visible quantity.</summary>
    internal PlotArea GetArea(Quantity quantity)
    {
        var range = Ranges[quantity];

        return new PlotArea(
            (float)Plot.Left,
            (float)Plot.Top,
            (float)Plot.Right,
            (float)Plot.Bottom,
            Start,
            End,
            quantity.FromAxis(range.Lowest, TemperatureUnit),
            quantity.FromAxis(range.Highest, TemperatureUnit));
    }

    /// <summary>Returns the width inside the axes. It is not positive if there is no room.</summary>
    internal static double GetPlotWidth(Size size, IEnumerable<Quantity> visible)
    {
        var (left, right) = GetMargins([.. visible]);

        return size.Width - left - right;
    }

    /// <summary>Returns the points of the curve of a visible slot and quantity.</summary>
    internal ReducedCurve Reduce(ChartSlot slot, Quantity quantity)
    {
        return _curves.GetOrAdd((slot, quantity), key =>
        {
            lock (key.Slot.History.Sync)
            {
                return CreateCurve(key);
            }
        });
    }

    /// <summary>Calculates the points of many curves at the same time.</summary>
    internal void ReduceAll(IReadOnlyCollection<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        var histories = curves.Select(curve => curve.Slot.History).Distinct().ToArray();

        // This thread holds the locks for all others, which only read. The user interface never has more than one of them.
        foreach (var history in histories)
        {
            history.Sync.Enter();
        }

        try
        {
            Parallel.ForEach(curves, curve => _curves.GetOrAdd(curve, CreateCurve));
        }
        finally
        {
            foreach (var history in histories)
            {
                history.Sync.Exit();
            }
        }
    }

    /// <summary>True if the other frame shows the same, but only has another height.</summary>
    /// <param name="other">What was drawn before.</param>
    /// <param name="maximum">How many times higher or lower it may be.</param>
    internal bool IsStretched(ChartFrame other, double maximum)
    {
        const double tolerance = 1;
        var factor = Plot.Height / other.Plot.Height;

        return Size.Width.Equals(other.Size.Width) && factor <= maximum && 1 / factor <= maximum && LooksLike(other with { Size = Size }, tolerance);
    }

    /// <summary>Returns the color of a curve.</summary>
    internal SKColor GetColor(ChartSlot slot, Quantity quantity) => HasSlotColors ? Colors.Slots[slot.Index] : Colors.Quantities[quantity];

    /// <summary>Returns the time at a horizontal position, which may be outside of the axes.</summary>
    internal double GetSeconds(double x) => Start + ((x - Plot.Left) / Plot.Width * (End - Start));

    /// <summary>Returns the horizontal position of a time, which may be outside of the axes.</summary>
    internal double GetX(double seconds) => Plot.Left + ((seconds - Start) / (End - Start) * Plot.Width);

    /// <summary>Returns the quantity whose vertical axis is at the point, or null if there is none.</summary>
    internal Quantity? FindAxis(Point point)
    {
        if (point.Y > Plot.Bottom)
        {
            return null;
        }

        var isLeft = point.X < Plot.Left;
        var distance = isLeft ? Plot.Left - point.X : point.X - Plot.Right;
        var axes = (isLeft ? LeftAxes : RightAxes).Where(Ranges.ContainsKey).ToArray();
        var index = (int)Math.Floor(distance / AxisWidth);

        return index >= 0 && index < axes.Length ? axes[index] : null;
    }

    /// <summary>
    /// True if it would look the same as the other one, or almost: with a time range of hours, a new reading moves the curves by
    /// much less than a pixel.
    /// </summary>
    /// <param name="other">What was drawn before.</param>
    /// <param name="tolerance">How far everything may have moved, in pixels.</param>
    internal bool LooksLike(ChartFrame other, double tolerance)
    {
        return ReferenceEquals(Colors, other.Colors)
            && ReferenceEquals(Texts, other.Texts)
            && Size == other.Size
            && TemperatureUnit == other.TemperatureUnit
            && HighlightedSlot == other.HighlightedSlot
            && Ranges.Count == other.Ranges.Count
            && Ranges.All(range => other.Ranges.TryGetValue(range.Key, out var axis) && axis == range.Value)
            && IsNear(GetX(other.Start), Plot.Left, tolerance)
            && IsNear(GetX(other.End), Plot.Right, tolerance)
            && Slots.Count == other.Slots.Count
            && Slots.Zip(other.Slots, (first, second) => LooksLike(first, second, tolerance)).All(isSame => isSame);
    }

    #endregion

    #region Private Methods

    private static bool IsNear(double first, double second, double tolerance) => Math.Abs(first - second) < tolerance;

    private bool LooksLike(ChartSlotState slot, ChartSlotState other, double tolerance)
    {
        return slot.Slot == other.Slot
            && IsNear(GetX(other.Head), GetX(slot.Head), tolerance)
            && slot.LatestValues.All(value => IsSameHeight(value.Key, value.Value, other.LatestValues[value.Key], tolerance));
    }

    /// <summary>The history has to be locked.</summary>
    private ReducedCurve CreateCurve((ChartSlot Slot, Quantity Quantity) key)
    {
        var (slot, quantity) = key;
        var state = Slots.First(state => state.Slot == slot);
        var area = GetArea(quantity);
        var curve = new CurveReducer(slot.History, quantity, area, state.Count).Reduce();

        if (state.Blend < 1)
        {
            curve = curve.BlendFrom(new CurveReducer(slot.History, quantity, area, state.PreviousCount).Reduce(), (float)state.Blend);
        }

        return curve.Trim(float.NegativeInfinity, area.GetX(state.Head));
    }

    private bool IsSameHeight(Quantity quantity, float first, float second, double tolerance)
    {
        var area = GetArea(quantity);

        return first.Equals(second) || IsNear(area.GetY(first), area.GetY(second), tolerance);
    }

    private static (float Left, float Right) GetMargins(IReadOnlyCollection<Quantity> visible)
    {
        return (Math.Max(MinimumMargin, LeftAxes.Count(visible.Contains) * AxisWidth),
            Math.Max(MinimumMargin, RightAxes.Count(visible.Contains) * AxisWidth));
    }

    private static Rect GetPlot(Size size, IReadOnlyDictionary<Quantity, AxisRange> ranges)
    {
        var (left, right) = GetMargins([.. ranges.Keys]);

        return new Rect(
            left, HeaderHeight, Math.Max(0, size.Width - left - right), Math.Max(0, size.Height - HeaderHeight - TimeAxisHeight));
    }

    #endregion
}
