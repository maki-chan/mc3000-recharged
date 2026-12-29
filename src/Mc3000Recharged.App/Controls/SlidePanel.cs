using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Mc3000Recharged.App.Controls;

/// <summary>
/// Slides its content in from the right edge and out again, unless animations are switched off in the system. Only the panel itself
/// moves, so nothing has to be arranged again for each frame. It needs a fixed width.
/// </summary>
internal sealed class SlidePanel : MovingDecorator
{
    #region Fields

    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<SlidePanel, bool>(nameof(IsOpen));

    private readonly TranslateTransform _offset = new();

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

        Move(IsOpen);
    }

    protected override void OnMoved() => ShowPosition();

    #endregion

    #region Private Methods

    private void ShowPosition()
    {
        IsVisible = IsOpen || Animation.IsRunning;
        _offset.X = Animation.IsRunning ? (1 - Animation.Position) * Width : 0;
    }

    #endregion
}
