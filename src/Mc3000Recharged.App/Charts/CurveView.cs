using Avalonia;

namespace Mc3000Recharged.App.Charts;

/// <summary>The part of a curve that fills the chart, in seconds and millivolts.</summary>
/// <param name="Start">The time at the left edge.</param>
/// <param name="End">The time at the right edge.</param>
/// <param name="Bottom">The voltage at the lower edge.</param>
/// <param name="Top">The voltage at the upper edge.</param>
/// <param name="Tip">The time up to which the curve is drawn.</param>
internal readonly record struct CurveView(double Start, double End, double Bottom, double Top, double Tip)
{
    #region Properties

    internal double Duration => End - Start;

    internal double Span => Top - Bottom;

    #endregion

    #region Internal Methods

    /// <summary>Returns the view between two others.</summary>
    /// <param name="from">The view for the progress 0.</param>
    /// <param name="to">The view for the progress 1.</param>
    /// <param name="progress">A value from 0 to 1.</param>
    internal static CurveView Interpolate(CurveView from, CurveView to, double progress)
    {
        return new CurveView(
            double.Lerp(from.Start, to.Start, progress),
            double.Lerp(from.End, to.End, progress),
            double.Lerp(from.Bottom, to.Bottom, progress),
            double.Lerp(from.Top, to.Top, progress),
            double.Lerp(from.Tip, to.Tip, progress));
    }

    /// <summary>Returns the position in the chart. X goes from 0 at the left to 1 at the right, and Y from 0 at the bottom to 1 at the top.</summary>
    internal Point GetPosition(Point point) => new((point.X - Start) / Duration, (point.Y - Bottom) / Span);

    #endregion
}
