using Avalonia;

namespace Mc3000Recharged.App.Controls;

/// <summary>
/// Changes its height smoothly after its content was replaced by a smaller or larger one, so that everything below it slides up or down.
/// The content itself has its new size at once and has to clip what does not fit yet.
/// </summary>
internal sealed class HeightSlider : MovingDecorator
{
    #region Fields

    public static readonly StyledProperty<bool> IsCompactProperty = AvaloniaProperty.Register<HeightSlider, bool>(nameof(IsCompact));

    /// <summary>The height at the beginning of the movement.</summary>
    private double _startHeight;

    #endregion

    #region Properties

    /// <summary>Tells which content is visible. Only a change of this value is animated.</summary>
    public bool IsCompact
    {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    internal bool IsMoving => Animation.IsRunning;

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsCompactProperty)
        {
            _startHeight = Bounds.Height;
            Restart();
        }
    }

    protected override void OnMoved() => InvalidateMeasure();

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);

        return Animation.IsRunning ? size.WithHeight(double.Lerp(_startHeight, size.Height, Animation.Position)) : size;
    }

    #endregion
}
