using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Mc3000Recharged.App.Controls;

/// <summary>Moves its content with a <see cref="SlideAnimation"/>, unless animations are switched off in the system.</summary>
internal abstract class MovingDecorator : Decorator
{
    #region Fields

    private bool _isFrameRequested;

    #endregion

    #region Properties

    protected SlideAnimation Animation { get; private set; } = new();

    #endregion

    #region Protected Methods

    /// <summary>Moves to the other position. If it is still moving, it turns around where it is.</summary>
    protected void Move(bool isInside)
    {
        // Without a visible window, there are no frames that could end the movement.
        var hasFrames = this.GetVisualParent()?.IsEffectivelyVisible == true && TopLevel.GetTopLevel(this) is not null;
        Animation.Move(isInside, hasFrames && !SystemMotion.IsReduced);
        OnMoved();
        RequestFrame();
    }

    /// <summary>Moves from the beginning to the end, no matter where it is now.</summary>
    protected void Restart()
    {
        Animation = new SlideAnimation();
        Move(isInside: true);
    }

    /// <summary>Called for each new position.</summary>
    protected abstract void OnMoved();

    #endregion

    #region Private Methods

    private void RequestFrame()
    {
        if (_isFrameRequested || !Animation.IsRunning || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        _isFrameRequested = true;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        _isFrameRequested = false;
        Animation.Advance(time);
        OnMoved();
        RequestFrame();
    }

    #endregion
}
