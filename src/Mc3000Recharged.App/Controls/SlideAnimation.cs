using Avalonia.Animation.Easings;

namespace Mc3000Recharged.App.Controls;

/// <summary>Calculates how far a panel has slid into the window.</summary>
internal sealed class SlideAnimation
{
    #region Fields

    /// <summary>Short, because the user is waiting for the panel.</summary>
    internal static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(220);

    private readonly CubicEaseOut _easing = new();
    private double _from;
    private double _to;
    private TimeSpan? _startTime;

    #endregion

    #region Properties

    /// <summary>From 0, which is outside of the window, to 1, which is completely inside.</summary>
    internal double Position { get; private set; }

    internal bool IsRunning { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>Moves the panel in or out. If it is still moving, it turns around where it is.</summary>
    internal void Move(bool isInside, bool isAnimated)
    {
        _from = Position;
        _to = isInside ? 1 : 0;
        _startTime = null;
        IsRunning = isAnimated && !_from.Equals(_to);

        if (!IsRunning)
        {
            Position = _to;
        }
    }

    /// <summary>Calculates <see cref="Position"/> for the next frame.</summary>
    /// <param name="time">The time of the frame, from any starting point.</param>
    internal void Advance(TimeSpan time)
    {
        if (!IsRunning)
        {
            return;
        }

        // The first frame can take longer, because the content is arranged then. It does not count.
        _startTime ??= time;
        var progress = Math.Clamp((time - _startTime.Value) / Duration, 0, 1);
        IsRunning = progress < 1;
        Position = IsRunning ? double.Lerp(_from, _to, _easing.Ease(progress)) : _to;
    }

    #endregion
}
