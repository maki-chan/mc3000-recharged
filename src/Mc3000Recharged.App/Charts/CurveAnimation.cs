using Avalonia.Animation.Easings;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Moves a curve smoothly to the left when it gets a new point. The points themselves never change their values. Only the
/// visible part moves, and the curve grows into it.
/// </summary>
internal sealed class CurveAnimation
{
    #region Constants

    /// <summary>A smaller part of the width is less than a pixel. Moving it would only cost computing time.</summary>
    private const double MinimumHorizontalChange = 1.0 / 500;

    /// <summary>The same for the height, which is much smaller.</summary>
    private const double MinimumVerticalChange = 1.0 / 40;

    #endregion

    #region Fields

    /// <summary>Shorter than the time between two points, so that the curve comes to rest and needs no computing time then.</summary>
    internal static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(600);

    private readonly CubicEaseOut _easing = new();
    private CurveView _from;
    private TimeSpan? _startTime;

    #endregion

    #region Properties

    internal VoltageCurve? Curve { get; private set; }

    /// <summary>The part of the curve to draw now.</summary>
    internal CurveView View { get; private set; }

    internal bool IsRunning { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>
    /// Shows another curve. If the last movement has not ended yet, the new one goes on from the current position, so that
    /// movements never queue up.
    /// </summary>
    internal void Show(VoltageCurve? curve, bool isAnimated)
    {
        var previous = Curve;
        Curve = curve;
        _startTime = null;
        IsRunning = false;

        if (curve is null)
        {
            return;
        }

        // The first curve is drawn from left to right.
        _from = previous is null ? curve.View with { Tip = curve.View.Start } : View;
        IsRunning = isAnimated && (previous is null || (previous.Range == curve.Range && IsVisibleChange(previous, curve)));

        if (IsRunning && previous is not null)
        {
            Curve = AddOlderPoints(curve, previous);
        }

        View = IsRunning ? _from : curve.View;
    }

    /// <summary>Calculates <see cref="View"/> for the next frame.</summary>
    /// <param name="time">The time of the frame, from any starting point.</param>
    internal void Advance(TimeSpan time)
    {
        if (!IsRunning || Curve is not { } curve)
        {
            return;
        }

        _startTime ??= time;
        var progress = Math.Clamp((time - _startTime.Value) / Duration, 0, 1);
        IsRunning = progress < 1;
        View = IsRunning ? CurveView.Interpolate(_from, curve.View, _easing.Ease(progress)) : curve.View;
    }

    #endregion

    #region Private Methods

    /// <summary>
    /// The new curve may begin later than the current view. Without the points in between, there would be a gap at the left edge
    /// until the movement has ended.
    /// </summary>
    private VoltageCurve AddOlderPoints(VoltageCurve curve, VoltageCurve previous)
    {
        var older = previous.Points.TakeWhile(point => point.X < curve.Points[0].X).ToArray();
        var first = Math.Max(0, Array.FindLastIndex(older, point => point.X <= _from.Start));

        return curve with { Points = [.. older.Skip(first), .. curve.Points] };
    }

    private bool IsVisibleChange(VoltageCurve previous, VoltageCurve next)
    {
        var view = next.View;
        var horizontal = Math.Max(Math.Abs(view.Start - _from.Start), Math.Abs(view.End - _from.End));
        double[] vertical = [view.Bottom - _from.Bottom, view.Top - _from.Top, next.Points[^1].Y - previous.Points[^1].Y];

        return horizontal > MinimumHorizontalChange * view.Duration || vertical.Max(Math.Abs) > MinimumVerticalChange * view.Span;
    }

    #endregion
}
