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

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<LineSample, IBrush?>(nameof(Stroke));

    #endregion

    #region Properties

    public Quantity Quantity
    {
        get => GetValue(QuantityProperty);
        set => SetValue(QuantityProperty, value);
    }

    /// <summary>The color of the line. Null for the one of the quantity, whose line is solid then, as in the chart.</summary>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    #endregion

    #region Constructors

    static LineSample() => AffectsRender<LineSample>(QuantityProperty, StrokeProperty);

    public LineSample() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        var brush = Stroke ?? (this.TryFindResource(Quantity.BrushKey, ActualThemeVariant, out var resource) ? resource as IBrush : null);
        var middle = Bounds.Height / 2;
        context.DrawLine(CreatePen(brush, LineWidth, Stroke is null ? [] : Quantity.Dashes), new Point(0, middle), new Point(Bounds.Width, middle));
    }

    #endregion

    #region Internal Methods

    /// <param name="brush">The color of the line.</param>
    /// <param name="width">The thickness of the line in pixels.</param>
    /// <param name="dashes">The lengths of the dashes and the gaps between them in pixels. Empty for a solid line.</param>
    internal static Pen CreatePen(IBrush? brush, double width, IReadOnlyList<float> dashes)
    {
        // The lengths of a pen are multiples of its width.
        return new Pen(brush, width, dashes.Count > 0 ? new DashStyle(dashes.Select(length => length / width), 0) : null);
    }

    #endregion

    #region Protected Methods

    protected override Size MeasureOverride(Size availableSize) => new(SampleWidth, SampleHeight);

    #endregion
}
