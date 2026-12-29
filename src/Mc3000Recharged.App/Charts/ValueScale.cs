using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Decides which values a vertical axis shows. It follows the values until the user drags the axis. The voltage hardly changes
/// compared to its size, so its axis only contains the visible ones and is stretched around its middle. All others begin at 0, which
/// stays where it is. Only the temperature can go below 0.
/// </summary>
internal sealed class ValueScale(Quantity quantity)
{
    #region Constants

    /// <summary>The number of steps in a common field.</summary>
    internal const int DefaultStepCount = 6;

    /// <summary>The number of steps in a stacked field, which is lower.</summary>
    internal const int StackedStepCount = 3;

    /// <summary>Close to the fixed value, the axis is hardly stretched, because a small movement would change it too much.</summary>
    private const double MinimumDragDistance = 0.1;

    /// <summary>How much larger than the automatic range an axis can become.</summary>
    private const double MaximumStretch = 10;

    #endregion

    #region Fields

    private static readonly double[] RoundFactors = [1, 2, 5, 10];

    /// <summary>More of them for axes with a wide range, so that the curves use most of the height.</summary>
    private static readonly double[] FineFactors = [1, 2, 3, 4, 5, 6, 8, 10];

    /// <summary>With only a few steps, the next larger one would often leave one half of the height empty.</summary>
    private static readonly double[] StackedFactors = [1, 1.5, 2, 3, 4, 5, 6, 8, 10];

    /// <summary>The range at the beginning of a drag. Null if the axis is not dragged.</summary>
    private AxisRange? _dragStart;

    private double _dragPosition;
    private AxisRange _automatic = CreateRange(
        0, quantity == Quantity.Voltage ? 1 : GetMinimumStep(quantity, TemperatureUnit.Celsius), DefaultStepCount);

    #endregion

    #region Properties

    internal AxisRange Range => Manual is { } manual ? manual with { Step = RoundUp(manual.Span / StepCount, RoundFactors) } : _automatic;

    /// <summary>
    /// All automatic axes of a common field have the same number of steps, so that their labels are at the same lines of the grid.
    /// Another number takes effect as soon as the axis is fitted to its values again.
    /// </summary>
    internal int StepCount { get; set; } = DefaultStepCount;

    internal bool IsAutomatic => Manual is null;

    /// <summary>The unit of the axis if it shows the temperature. Another one makes the axis automatic again.</summary>
    internal TemperatureUnit TemperatureUnit
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Reset();
            }
        }
    }

    /// <summary>Set by the user.</summary>
    private AxisRange? Manual { get; set; }

    #endregion

    #region Internal Methods

    /// <summary>Fits the axis to the visible values, which are in the unit of the axis.</summary>
    internal void Fit(double lowest, double highest)
    {
        // A little more than a round step, so that it is rounded up to the next one.
        const double nextStep = 1.01;

        // Only different types of batteries are so far apart.
        const double wideVoltage = 2;
        var fineFactors = StepCount == StackedStepCount ? StackedFactors : FineFactors;
        var factors = highest - lowest > wideVoltage ? fineFactors : RoundFactors;

        if (quantity != Quantity.Voltage)
        {
            factors = fineFactors;
            lowest = quantity == Quantity.Temperature ? Math.Min(lowest, 0) : 0;
            highest = Math.Max(highest, 0);
        }

        // The smallest range does not depend on the number of steps.
        var minimumStep = GetMinimumStep(quantity, TemperatureUnit) * DefaultStepCount / StepCount;
        var step = RoundUp(Math.Max((highest - lowest) / StepCount, minimumStep), factors);
        var range = CreateRange(RoundDown(lowest, step), step, StepCount);

        // The lower edge is a round value, so the highest value may not fit any more.
        while (range.Highest < highest)
        {
            step = RoundUp(step * nextStep, factors);
            range = CreateRange(RoundDown(lowest, step), step, StepCount);
        }

        _automatic = range;
    }

    /// <param name="position">Where the axis is held, from 0 at the bottom to 1 at the top.</param>
    internal void BeginDrag(double position)
    {
        _dragStart = Range;
        _dragPosition = position;
    }

    /// <summary>The value that the user holds follows the pointer.</summary>
    /// <param name="position">From 0 at the bottom to 1 at the top. It may be outside of the axis.</param>
    internal void Drag(double position)
    {
        if (_dragStart is not { } start || position.Equals(_dragPosition))
        {
            return;
        }

        // Only this value stays where it is. Below it, the axis is stretched in the other direction.
        var center = quantity == Quantity.Voltage ? (start.Lowest + start.Highest) / 2 : 0;
        var centerPosition = (center - start.Lowest) / start.Span;
        var direction = _dragPosition < centerPosition ? -1 : 1;
        var before = Math.Max((_dragPosition - centerPosition) * direction, MinimumDragDistance);
        var after = Math.Max((position - centerPosition) * direction, MinimumDragDistance);
        var span = Math.Clamp(start.Span * before / after, GetMinimumStep(quantity, TemperatureUnit), _automatic.Span * MaximumStretch);
        var factor = span / start.Span;
        var lowest = center + ((start.Lowest - center) * factor);
        var highest = center + ((start.Highest - center) * factor);

        // There are no negative voltages, so from there on, only the upper half goes on.
        lowest = quantity == Quantity.Voltage ? Math.Max(0, lowest) : lowest;
        Manual = new AxisRange(lowest, highest, RoundUp((highest - lowest) / StepCount, RoundFactors));
    }

    internal void EndDrag() => _dragStart = null;

    internal void Reset()
    {
        _dragStart = null;
        Manual = null;
    }

    #endregion

    #region Private Methods

    private static AxisRange CreateRange(double lowest, double step, int stepCount) => new(lowest, lowest + (stepCount * step), step);

    /// <summary>The smallest step of the automatic range in a common field. Without it, the noise of a constant value would fill the whole height.</summary>
    private static double GetMinimumStep(Quantity quantity, TemperatureUnit temperatureUnit)
    {
        const double volts = 0.01;
        const double amperes = 0.05;
        const double milliampereHours = 10;
        const double celsius = 10;
        const double fahrenheit = 20;

        return quantity switch
        {
            Quantity.Voltage => volts,
            Quantity.Current => amperes,
            Quantity.Capacity => milliampereHours,
            Quantity.Temperature => temperatureUnit == TemperatureUnit.Fahrenheit ? fahrenheit : celsius,
            _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a single quantity."),
        };
    }

    /// <summary>Returns the next step that is easy to read, such as 0.2 or 500.</summary>
    private static double RoundUp(double step, double[] factors)
    {
        const double tolerance = 1e-9;
        var power = Math.Pow(10, Math.Floor(Math.Log10(step) + tolerance));

        return factors.First(factor => factor * power >= step * (1 - tolerance)) * power;
    }

    private static double RoundDown(double value, double step)
    {
        const double tolerance = 1e-6;

        return Math.Floor((value / step) + tolerance) * step;
    }

    #endregion
}
