using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Mc3000Recharged.App.Controls;

/// <summary>
/// Slides its content in from the right edge and out again, unless animations are switched off in the system. Only the panel itself
/// moves, so nothing has to be arranged again for each frame. It needs a fixed width.
/// </summary>
internal sealed class SlidePanel : Decorator
{
    #region Fields

    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<SlidePanel, bool>(nameof(IsOpen));

    private readonly SlideAnimation _animation = new();
    private readonly TranslateTransform _offset = new();
    private bool _isFrameRequested;

    #endregion

    #region Properties

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    #endregion

    #region Constructors

    public SlidePanel()
    {
        RenderTransform = _offset;
        ShowPosition();
    }

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property != IsOpenProperty)
        {
            return;
        }

        // While it slides out, the panel only looks as if it was still there.
        IsHitTestVisible = IsOpen;
        KeyboardNavigation.SetTabNavigation(this, IsOpen ? KeyboardNavigationMode.Continue : KeyboardNavigationMode.None);

        if (!IsOpen && IsKeyboardFocusWithin)
        {
            TopLevel.GetTopLevel(this)?.FocusManager.Focus(null);
        }

        // Without a visible window, there are no frames that could end the movement.
        var hasFrames = this.GetVisualParent()?.IsEffectivelyVisible == true && TopLevel.GetTopLevel(this) is not null;
        _animation.Move(IsOpen, hasFrames && !SystemMotion.IsReduced);
        ShowPosition();
        RequestFrame();
    }

    #endregion

    #region Private Methods

    private void ShowPosition()
    {
        IsVisible = IsOpen || _animation.IsRunning;
        _offset.X = _animation.IsRunning ? (1 - _animation.Position) * Width : 0;
    }

    private void RequestFrame()
    {
        if (_isFrameRequested || !_animation.IsRunning || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        _isFrameRequested = true;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        _isFrameRequested = false;
        _animation.Advance(time);
        ShowPosition();
        RequestFrame();
    }

    #endregion
}
