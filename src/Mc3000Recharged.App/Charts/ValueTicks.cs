using System.Globalization;
using Mc3000Recharged.App.Enums;
using ScottPlot;

namespace Mc3000Recharged.App.Charts;

/// <summary>Labels a vertical axis with the round values of its range, or with some of them if there is not enough room.</summary>
/// <param name="quantity">The quantity of the axis.</param>
/// <param name="step">The distance between two values.</param>
/// <param name="height">The height of the axis in pixels. ScottPlot only knows the height of all stacked fields together.</param>
/// <param name="culture">Decides on the format of numbers.</param>
internal sealed class ValueTicks(Quantity quantity, double step, double height, CultureInfo culture) : ITickGenerator
{
    #region Constants

    private const int DefaultMaximumCount = 20;

    /// <summary>With less room for each label, only the first and the last one of the automatic range are left.</summary>
    private const double MinimumDistance = 13;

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
        var distance = height * step / range.Length;
        var stride = distance < MinimumDistance ? Math.Max(1, count - 1) : 1;
        Ticks =
        [
            .. Enumerable.Range(first, count)
                .Where(index => (index - first) % stride == 0)
                .Select(index => new Tick(index * step, (index * step).ToString(format, culture))),
        ];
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
