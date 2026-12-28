using System.Collections.Concurrent;
using Avalonia;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Everything that is needed to draw a chart once. It never changes, because it is created by the thread of the user interface and
/// drawn by another one. Only the history grows in the meantime.
/// </summary>
/// <param name="Size">The size of the whole chart, including the axes.</param>
/// <param name="History">The readings.</param>
/// <param name="Start">The time at the left edge in seconds.</param>
/// <param name="End">The time at the right edge in seconds.</param>
/// <param name="Ranges">The axis of each visible quantity, in the unit that is written above it.</param>
/// <param name="TemperatureUnit">The unit of the axis for the temperature. The readings are always in °C.</param>
/// <param name="Head">The time up to which the curves are drawn, in seconds.</param>
/// <param name="Count">The number of rows of the history to draw.</param>
/// <param name="PreviousCount">The number of rows that were drawn before the latest reading.</param>
/// <param name="Blend">From 0, where the curves have the same heights as before the latest reading, to 1.</param>
/// <param name="LatestValues">The value of each visible quantity at the end of the curves, which is NaN if it is missing.</param>
/// <param name="Colors">The colors of the current theme.</param>
/// <param name="Texts">The current language.</param>
internal sealed record ChartFrame(
    Size Size,
    SlotHistory History,
    double Start,
    double End,
    IReadOnlyDictionary<Quantity, AxisRange> Ranges,
    TemperatureUnit TemperatureUnit,
    double Head,
    int Count,
    int PreviousCount,
    double Blend,
    IReadOnlyDictionary<Quantity, float> LatestValues,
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
    private readonly ConcurrentDictionary<Quantity, ReducedCurve> _curves = new();

    #endregion

    #region Properties

    /// <summary>The rectangle inside the axes.</summary>
    internal Rect Plot { get; } = GetPlot(Size, Ranges);

    internal bool IsDrawable => Plot is { Width: > 0, Height: > 0 };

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

    /// <summary>Returns the points of the curve of a visible quantity.</summary>
    internal ReducedCurve Reduce(Quantity quantity) => _curves.GetOrAdd(quantity, CreateCurve);

    /// <summary>Returns the time at a horizontal position, which may be outside of the axes.</summary>
    internal double GetSeconds(double x) => Start + ((x - Plot.Left) / Plot.Width * (End - Start));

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
        return ReferenceEquals(History, other.History)
            && ReferenceEquals(Colors, other.Colors)
            && ReferenceEquals(Texts, other.Texts)
            && Size == other.Size
            && TemperatureUnit == other.TemperatureUnit
            && Ranges.Count == other.Ranges.Count
            && Ranges.All(range => other.Ranges.TryGetValue(range.Key, out var axis) && axis == range.Value)
            && IsNear(GetX(other.Start), Plot.Left, tolerance)
            && IsNear(GetX(other.End), Plot.Right, tolerance)
            && IsNear(GetX(other.Head), GetX(Head), tolerance)
            && LatestValues.All(value => IsSameHeight(value.Key, value.Value, other.LatestValues[value.Key], tolerance));
    }

    #endregion

    #region Private Methods

    private static bool IsNear(double first, double second, double tolerance) => Math.Abs(first - second) < tolerance;

    private ReducedCurve CreateCurve(Quantity quantity)
    {
        var area = GetArea(quantity);
        ReducedCurve curve;

        lock (History.Sync)
        {
            curve = new CurveReducer(History, quantity, area, Count).Reduce();

            if (Blend < 1)
            {
                curve = curve.BlendFrom(new CurveReducer(History, quantity, area, PreviousCount).Reduce(), (float)Blend);
            }
        }

        return curve.Trim(float.NegativeInfinity, area.GetX(Head));
    }

    private double GetX(double seconds) => Plot.Left + ((seconds - Start) / (End - Start) * Plot.Width);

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
