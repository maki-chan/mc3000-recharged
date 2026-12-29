using System.Globalization;
using Mc3000Recharged.App.Enums;
using ScottPlot;

namespace Mc3000Recharged.App.Charts;

/// <summary>Labels a vertical axis with the round values of its range.</summary>
internal sealed class ValueTicks(Quantity quantity, double step, CultureInfo culture) : ITickGenerator
{
    #region Constants

    private const int DefaultMaximumCount = 20;

    #endregion

    #region Properties

    public Tick[] Ticks { get; private set; } = [];

    public int MaxTickCount { get; set; } = DefaultMaximumCount;

    #endregion

    #region Public Methods

    public void Regenerate(CoordinateRange range, Edge edge, PixelLength size, Paint paint, LabelStyle labelStyle)
    {
        const double tolerance = 1e-6;
        var first = (int)Math.Ceiling((range.Min / step) - tolerance);
        var last = (int)Math.Floor((range.Max / step) + tolerance);
        var count = Math.Clamp(last - first + 1, 0, MaxTickCount);
        var format = GetFormat();
        Ticks = [.. Enumerable.Range(first, count).Select(index => new Tick(index * step, (index * step).ToString(format, culture)))];
    }

    #endregion

    #region Private Methods

    /// <summary>As many decimals as the step needs, and a few more for quantities that are small numbers.</summary>
    private string GetFormat()
    {
        const double tolerance = 1e-9;
        var minimum = quantity switch
        {
            Quantity.Voltage => 2,
            Quantity.Current => 1,
            _ => 0,
        };
        var needed = (int)Math.Ceiling(-Math.Log10(step) - tolerance);

        return $"N{Math.Max(minimum, needed)}";
    }

    #endregion
}
