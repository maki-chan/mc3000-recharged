using Avalonia;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Where everything is in a chart. Either all curves share one field with an axis for each quantity at its sides, or there are several
/// fields, stacked above a common time axis. Those of the slots have the same axes at their sides and the values above them. Those of
/// the quantities have one axis each, and room for the values at the right.
/// </summary>
internal sealed class ChartGeometry
{
    #region Constants

    internal const float AxisWidth = 48;
    internal const float TimeAxisHeight = 28;

    /// <summary>For the values next to the fields of the quantities.</summary>
    internal const double LegendWidth = 164;

    /// <summary>Between the fields of two quantities, so that the labels at their edges do not overlap.</summary>
    internal const double QuantityDistance = 16;

    /// <summary>Between the fields of two slots. There is a line of text between their labels.</summary>
    internal const double SlotDistance = 24;

    /// <summary>For the units above the axes.</summary>
    private const double HeaderHeight = 40;

    /// <summary>Only as much as the units need, because there are several fields below them.</summary>
    private const double SlotHeaderHeight = 34;

    /// <summary>For one half of the highest label. The fields of the quantities have their units next to them.</summary>
    private const double QuantityHeaderHeight = 10;

    /// <summary>With less, there would be no room for the values of all slots next to a quantity.</summary>
    private const double MinimumQuantityHeight = 45;

    /// <summary>So that four slots fit into the smallest window if the chart is enlarged.</summary>
    private const double MinimumSlotHeight = 34;

    /// <summary>Leaves room for one half of the first or last time if there is no axis at this side.</summary>
    private const float MinimumMargin = 24;

    #endregion

    #region Fields

    /// <summary>The axes on each side of a field with several of them, beginning with the one next to the curves.</summary>
    internal static readonly IReadOnlyList<Quantity> LeftAxes = [Quantity.Voltage, Quantity.Current];
    internal static readonly IReadOnlyList<Quantity> RightAxes = [Quantity.Capacity, Quantity.Temperature];

    private readonly ChartLayout _layout;
    private readonly Quantity[] _quantities;
    private readonly int[] _slots;

    #endregion

    #region Properties

    /// <summary>The rectangle inside the axes, which contains all fields.</summary>
    internal Rect Plot { get; }

    /// <summary>The rectangles for the curves, from top to bottom. There is always at least one. Without any room, their height is 0.</summary>
    internal IReadOnlyList<Rect> Fields { get; }

    #endregion

    #region Constructors

    /// <param name="size">The size of the whole chart, including the axes.</param>
    /// <param name="layout">Decides which fields there are.</param>
    /// <param name="quantities">The visible quantities, from top to bottom.</param>
    /// <param name="slots">The indexes of the slots that have any curves, from top to bottom.</param>
    internal ChartGeometry(Size size, ChartLayout layout, IEnumerable<Quantity> quantities, IEnumerable<int> slots)
    {
        _layout = layout;
        _quantities = [.. quantities];
        _slots = [.. slots];
        var isByQuantity = layout == ChartLayout.ByQuantity;
        var top = GetHeaderHeight(layout);
        var left = isByQuantity ? AxisWidth : Math.Max(MinimumMargin, LeftAxes.Count(_quantities.Contains) * AxisWidth);
        var right = isByQuantity ? LegendWidth : Math.Max(MinimumMargin, RightAxes.Count(_quantities.Contains) * AxisWidth);
        Plot = new Rect(left, top, Math.Max(0, size.Width - left - right), Math.Max(0, size.Height - top - TimeAxisHeight));

        var count = CountFields(layout, _quantities.Length, _slots.Length);
        var distance = GetDistance(layout);
        var height = ((Plot.Height + distance) / count) - distance;
        Fields = [.. Enumerable.Range(0, count).Select(row => new Rect(left, top + (row * (height + distance)), Plot.Width, Math.Max(0, height)))];
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns the number of fields, which is never 0.</summary>
    internal static int CountFields(ChartLayout layout, int quantityCount, int slotCount)
    {
        var count = layout switch
        {
            ChartLayout.Mixed => 1,
            ChartLayout.BySlot => slotCount,
            ChartLayout.ByQuantity => quantityCount,
            _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, "Unknown layout."),
        };

        return Math.Max(1, count);
    }

    /// <summary>Returns the height that a chart needs at least, including the time axis.</summary>
    internal static double GetMinimumHeight(ChartLayout layout, int fieldCount)
    {
        var distance = GetDistance(layout);
        var height = layout == ChartLayout.BySlot ? MinimumSlotHeight : MinimumQuantityHeight;

        return GetHeaderHeight(layout) + (fieldCount * (height + distance)) - distance + TimeAxisHeight;
    }

    /// <summary>Returns the rectangle for the curve of a visible slot and quantity.</summary>
    internal Rect GetField(int slot, Quantity quantity)
    {
        var row = _layout switch
        {
            ChartLayout.BySlot => Array.IndexOf(_slots, slot),
            ChartLayout.ByQuantity => Array.IndexOf(_quantities, quantity),
            _ => 0,
        };

        // Slots without any values have no field of their own.
        return Fields[Math.Max(0, row)];
    }

    /// <summary>Returns the vertical axis at a point, or null if there is none.</summary>
    internal ChartAxis? FindAxis(Point point)
    {
        if (point.Y > Plot.Bottom)
        {
            return null;
        }

        var row = Fields.TakeWhile(field => field.Bottom + (GetDistance(_layout) / 2) < point.Y).Count();
        var isLeft = point.X < Plot.Left;
        var index = (int)Math.Floor((isLeft ? Plot.Left - point.X : point.X - Plot.Right) / AxisWidth);
        var axes = _layout == ChartLayout.ByQuantity
            ? _quantities.Skip(row).Take(isLeft ? 1 : 0)
            : (isLeft ? LeftAxes : RightAxes).Where(_quantities.Contains);

        return index < 0 ? null : axes.Skip(index).Take(1).Select(quantity => (ChartAxis?)new ChartAxis(quantity, row)).FirstOrDefault();
    }

    #endregion

    #region Private Methods

    private static double GetHeaderHeight(ChartLayout layout)
    {
        return layout switch
        {
            ChartLayout.BySlot => SlotHeaderHeight,
            ChartLayout.ByQuantity => QuantityHeaderHeight,
            _ => HeaderHeight,
        };
    }

    private static double GetDistance(ChartLayout layout) => layout == ChartLayout.BySlot ? SlotDistance : QuantityDistance;

    #endregion
}
