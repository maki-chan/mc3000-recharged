using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>A short piece of the line that a quantity has in the chart.</summary>
internal sealed class LineSample : Control
{
    #region Constants

    private const double LineWidth = 2;
    private const double SampleWidth = 20;
    private const double SampleHeight = 10;

    #endregion

    #region Fields

    public static readonly StyledProperty<Quantity> QuantityProperty = AvaloniaProperty.Register<LineSample, Quantity>(nameof(Quantity));

    #endregion

    #region Properties

    public Quantity Quantity
    {
        get => GetValue(QuantityProperty);
        set => SetValue(QuantityProperty, value);
    }

    #endregion

    #region Constructors

    static LineSample() => AffectsRender<LineSample>(QuantityProperty);

    public LineSample() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        if (this.TryFindResource(Quantity.BrushKey, ActualThemeVariant, out var resource) && resource is IBrush brush)
        {
            var middle = Bounds.Height / 2;
            context.DrawLine(CreatePen(Quantity, brush, LineWidth), new Point(0, middle), new Point(Bounds.Width, middle));
        }
    }

    #endregion

    #region Internal Methods

    internal static Pen CreatePen(Quantity quantity, IBrush? brush, double width)
    {
        // The lengths of a pen are multiples of its width.
        var dashes = quantity.Dashes is { Count: > 0 } lengths ? new DashStyle(lengths.Select(length => length / width), 0) : null;

        return new Pen(brush, width, dashes);
    }

    #endregion

    #region Protected Methods

    protected override Size MeasureOverride(Size availableSize) => new(SampleWidth, SampleHeight);

    #endregion
}
