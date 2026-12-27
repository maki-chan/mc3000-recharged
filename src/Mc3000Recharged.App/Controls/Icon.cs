using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Mc3000Recharged.App.Controls;

/// <summary>An icon from Styles/Icons.axaml, which is drawn with lines in the color of the surrounding text.</summary>
internal sealed class Icon : Control
{
    #region Constants

    /// <summary>All icons are designed for a square of this size, with lines of this width.</summary>
    private const double DesignSize = 24;
    private const double DesignLineWidth = 2;
    private const double DefaultSize = 14;

    #endregion

    #region Fields

    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<Icon, Geometry?>(nameof(Data));

    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<Icon, double>(nameof(Size), DefaultSize);

    public static readonly StyledProperty<bool> IsFilledProperty = AvaloniaProperty.Register<Icon, bool>(nameof(IsFilled));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icon>();

    #endregion

    #region Properties

    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <summary>Only for icons with closed shapes that can still be recognized when they are filled.</summary>
    public bool IsFilled
    {
        get => GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    #endregion

    #region Constructors

    static Icon()
    {
        AffectsRender<Icon>(DataProperty, SizeProperty, IsFilledProperty, ForegroundProperty);
        AffectsMeasure<Icon>(SizeProperty);
    }

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        if (Data is not { } data)
        {
            return;
        }

        var pen = new Pen(Foreground, DesignLineWidth, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

        using (context.PushTransform(Matrix.CreateScale(Size / DesignSize, Size / DesignSize)))
        {
            context.DrawGeometry(IsFilled ? Foreground : null, pen, data);
        }
    }

    #endregion

    #region Protected Methods

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    #endregion
}
