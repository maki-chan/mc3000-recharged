using Avalonia.Animation.Easings;

namespace Mc3000Recharged.App.Charts;

/// <summary>Lets a vertical axis change its range smoothly.</summary>
internal sealed class RangeMotion
{
    #region Fields

    internal static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(350);

    private readonly CubicEaseOut _easing = new();
    private AxisRange _from;
    private AxisRange _to;
    private TimeSpan _startTime;

    #endregion

    #region Properties

    /// <summary>The range to draw now.</summary>
    internal AxisRange Range { get; private set; }

    internal bool IsRunning { get; private set; }

    #endregion

    #region Internal Methods

    /// <param name="range">The range to show at the end.</param>
    /// <param name="time">The current time, from any starting point.</param>
    /// <param name="isAnimated">False to show the range at once.</param>
    internal void MoveTo(AxisRange range, TimeSpan time, bool isAnimated)
    {
        if (range != _to)
        {
            _from = Range;
            _to = range;
            _startTime = time;
            IsRunning = true;
        }

        var progress = isAnimated ? Math.Clamp((time - _startTime) / Duration, 0, 1) : 1;
        IsRunning = IsRunning && progress < 1;
        Range = IsRunning ? Interpolate(_easing.Ease(progress)) : _to;
    }

    #endregion

    #region Private Methods

    /// <summary>The labels are the new ones from the beginning, and only move to their places.</summary>
    private AxisRange Interpolate(double progress)
    {
        return new AxisRange(double.Lerp(_from.Lowest, _to.Lowest, progress), double.Lerp(_from.Highest, _to.Highest, progress), _to.Step);
    }

    #endregion
}
