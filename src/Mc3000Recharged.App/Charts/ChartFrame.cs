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
/// <param name="Layout">Decides which curves share a field.</param>
/// <param name="Highlight">The curves that stand out from the others, or null.</param>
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
    ChartLayout Layout,
    ChartHighlight? Highlight,
    ChartColors Colors,
    ChartTexts Texts)
{
    #region Fields

    private readonly ChartGeometry _geometry = new(
        Size,
        Layout,
        QuantityExtensions.Each.Where(Ranges.ContainsKey),
        Slots.Select(state => state.Slot).Where(slot => slot.History.HasValues).Select(slot => slot.Index));

    /// <summary>Both threads need the same points.</summary>
    private readonly ConcurrentDictionary<(ChartSlot Slot, Quantity Quantity), ReducedCurve> _curves = new();

    #endregion

    #region Properties

    /// <summary>True if the next frames will have other heights, so that this one only has to look similar.</summary>
    internal bool IsResizing { get; init; }

    /// <summary>Labels the time axis with the time of day. Null for the time since the start.</summary>
    internal ChartClock? Clock { get; init; }

    /// <summary>True if the slots always have their names next to their curves. Then, the time axis ends a little later.</summary>
    internal bool HasFixedNames { get; init; }

    /// <summary>True if there are several fields, one below the other. Otherwise, all curves share one.</summary>
    internal bool IsStacked => Layout != ChartLayout.Mixed;

    /// <summary>The rectangle inside the axes, which contains all fields.</summary>
    internal Rect Plot => _geometry.Plot;

    /// <summary>The rectangles for the curves, from top to bottom.</summary>
    internal IReadOnlyList<Rect> Fields => _geometry.Fields;

    /// <summary>False if there is no room for the curves.</summary>
    internal bool IsDrawable => Plot is { Width: > 0, Height: > 0 } && Fields.All(rectangle => rectangle.Height > 0);

    /// <summary>The slots that have any curves. A slot whose first reading arrives later only appears in the next frame.</summary>
    internal IReadOnlyList<ChartSlot> SlotsWithValues { get; } = [.. Slots.Select(state => state.Slot).Where(slot => slot.History.HasValues)];

    #endregion

    #region Internal Methods

    /// <summary>Returns where to draw the readings of a visible slot and quantity.</summary>
    internal PlotArea GetArea(ChartSlot slot, Quantity quantity)
    {
        var range = Ranges[quantity];
        var field = GetField(slot, quantity);

        return new PlotArea(
            (float)field.Left,
            (float)field.Top,
            (float)field.Right,
            (float)field.Bottom,
            Start,
            End,
            quantity.FromAxis(range.Lowest, TemperatureUnit),
            quantity.FromAxis(range.Highest, TemperatureUnit));
    }

    /// <summary>Returns the rectangle for the curve of a visible slot and quantity.</summary>
    internal Rect GetField(ChartSlot slot, Quantity quantity) => _geometry.GetField(slot.Index, quantity);

    /// <summary>Returns a position on a vertical axis, from 0 at the bottom to 1 at the top. It may be outside.</summary>
    internal double GetAxisPosition(ChartAxis axis, double y)
    {
        // There may be fewer fields than at the time when the user began to drag the axis.
        var field = Fields[Math.Min(axis.Row, Fields.Count - 1)];

        return (field.Bottom - y) / field.Height;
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

    /// <summary>
    /// Returns the lengths of the dashes of a curve. They are only needed if the color does not already show the quantity. Otherwise, all
    /// lines are solid, because curves that are close to each other could hardly be told apart with dashes.
    /// </summary>
    internal IReadOnlyList<float> GetDashes(Quantity quantity) => HasSlotColors ? quantity.Dashes : [];

    /// <summary>True if a curve stands out from the others.</summary>
    internal bool IsHighlighted(ChartSlot slot, Quantity quantity) => Highlight?.Contains(slot.Index, quantity) == true;

    /// <summary>True if other curves stand out.</summary>
    internal bool IsPale(ChartSlot slot, Quantity quantity) => Highlight?.Contains(slot.Index, quantity) == false;

    /// <summary>
    /// Returns what stands out if the user points at a curve, or null if there is none at this point. The same curves of the other fields
    /// belong to it, so that they can be compared.
    /// </summary>
    internal ChartHighlight? FindHighlight(Point point)
    {
        const float usualDistance = 9;

        // In low fields, there would be no place left that does not belong to any curve.
        const float heightShare = 0.25f;

        // Between two curves that are close to each other, the smallest movement would change the result again and again.
        const float advantage = 2;

        if (!IsDrawable)
        {
            return null;
        }

        var maximumDistance = Math.Min(usualDistance, (float)Fields[0].Height * heightShare);
        var position = new SKPoint((float)point.X, (float)point.Y);
        var curves = SlotsWithValues
            .SelectMany(_ => QuantityExtensions.Each.Where(Ranges.ContainsKey), (first, second) => (Slot: first, Quantity: second))
            .Where(curve => GetField(curve.Slot, curve.Quantity).Contains(point))
            .Select(curve => (curve.Slot, curve.Quantity, Distance: Reduce(curve.Slot, curve.Quantity).GetDistance(position, maximumDistance)))
            .Where(curve => curve.Distance <= maximumDistance)
            .ToArray();

        if (curves.Length == 0)
        {
            return null;
        }

        var (slot, quantity, _) = curves.MinBy(curve => curve.Distance - (IsHighlighted(curve.Slot, curve.Quantity) ? advantage : 0));

        return Layout switch
        {
            ChartLayout.BySlot when Ranges.Count > 1 => new ChartHighlight(null, quantity),
            ChartLayout.ByQuantity when SlotsWithValues.Count > 1 => new ChartHighlight(slot.Index, null),
            _ => new ChartHighlight(slot.Index, quantity),
        };
    }

    /// <summary>Returns the time at a horizontal position, which may be outside of the axes.</summary>
    internal double GetSeconds(double x) => Start + ((x - Plot.Left) / Plot.Width * (End - Start));

    /// <summary>Returns the horizontal position of a time, which may be outside of the axes.</summary>
    internal double GetX(double seconds) => Plot.Left + ((seconds - Start) / (End - Start) * Plot.Width);

    /// <summary>Returns the vertical axis at a point, or null if there is none.</summary>
    internal ChartAxis? FindAxis(Point point) => _geometry.FindAxis(point);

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
            && Layout == other.Layout
            && Fields.Count == other.Fields.Count
            && TemperatureUnit == other.TemperatureUnit
            && Highlight == other.Highlight
            && Clock == other.Clock
            && HasFixedNames == other.HasFixedNames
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
            && slot.LatestValues.All(value => IsSameHeight(slot.Slot, value.Key, value.Value, other.LatestValues[value.Key], tolerance));
    }

    /// <summary>The history has to be locked.</summary>
    private ReducedCurve CreateCurve((ChartSlot Slot, Quantity Quantity) key)
    {
        var (slot, quantity) = key;
        var state = Slots.First(state => state.Slot == slot);
        var area = GetArea(slot, quantity);
        var curve = new CurveReducer(slot.History, quantity, area, state.Count).Reduce();

        if (state.Blend < 1)
        {
            curve = curve.BlendFrom(new CurveReducer(slot.History, quantity, area, state.PreviousCount).Reduce(), (float)state.Blend);
        }

        // The first readings are drawn as one point in their middle, which can be a little later than the head. Without that point, the
        // curve and its name would disappear for a moment.
        var end = area.GetX(state.Head);
        var start = curve.Parts.Count > 0 ? curve.Parts[0][0].X : end;

        return curve.Trim(float.NegativeInfinity, start > end && start - end <= CurveReducer.MaximumBlockWidth ? start : end);
    }

    private bool IsSameHeight(ChartSlot slot, Quantity quantity, float first, float second, double tolerance)
    {
        var area = GetArea(slot, quantity);

        return first.Equals(second) || IsNear(area.GetY(first), area.GetY(second), tolerance);
    }

    #endregion
}
