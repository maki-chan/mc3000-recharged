using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Mc3000Recharged.App.Controls;

namespace Mc3000Recharged.App.Charts;

/// <summary>A small curve without axes that ends with a dot. It moves smoothly when it gets a new point.</summary>
internal sealed class Sparkline : Control
{
    #region Constants

    private const double LineWidth = 2;
    private const double DotRadius = 4;
    private const double DotRingWidth = 2;
    private const double FillOpacity = 0.11;

    /// <summary>The part of the height below the lowest point, so that there is always some filled area.</summary>
    private const double BaseHeight = 0.2;

    #endregion

    #region Fields

    public static readonly StyledProperty<VoltageCurve?> CurveProperty = AvaloniaProperty.Register<Sparkline, VoltageCurve?>(nameof(Curve));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(Stroke));

    /// <summary>The background of the control, which separates the dot from the curve.</summary>
    public static readonly StyledProperty<IBrush?> RingProperty = AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(Ring));

    private readonly CurveAnimation _animation = new();
    private bool _isFrameRequested;

    #endregion

    #region Properties

    public VoltageCurve? Curve
    {
        get => GetValue(CurveProperty);
        set => SetValue(CurveProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public IBrush? Ring
    {
        get => GetValue(RingProperty);
        set => SetValue(RingProperty, value);
    }

    #endregion

    #region Constructors

    static Sparkline() => AffectsRender<Sparkline>(CurveProperty, StrokeProperty, RingProperty);

    // A part of the curve may be above or below the chart while the scale is changing.
    public Sparkline() => ClipToBounds = true;

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        // Otherwise, only the curve itself would notice the mouse.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        var positions = _animation.Curve?.GetPositions(_animation.View) ?? [];

        if (positions.Count < 2 || Stroke is not { } stroke)
        {
            return;
        }

        const double margin = DotRadius + (DotRingWidth / 2);
        var width = Bounds.Width - (2 * margin);
        var height = (Bounds.Height * (1 - BaseHeight)) - margin;
        var points = positions.Select(point => new Point(margin + (point.X * width), margin + ((1 - point.Y) * height))).ToArray();
        var pen = new Pen(stroke, LineWidth, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

        using (context.PushOpacity(FillOpacity))
        {
            Point[] area = [new(points[0].X, Bounds.Height), .. points, new(points[^1].X, Bounds.Height)];
            context.DrawGeometry(stroke, null, new PolylineGeometry(area, isFilled: true));
        }

        context.DrawGeometry(null, pen, new PolylineGeometry(points, isFilled: false));
        context.DrawEllipse(stroke, new ImmutablePen(Ring?.ToImmutable(), DotRingWidth), points[^1], DotRadius, DotRadius);
    }

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == CurveProperty)
        {
            // Without a window, there are no frames that could end the movement.
            var hasFrames = IsEffectivelyVisible && TopLevel.GetTopLevel(this) is not null;
            _animation.Show(Curve, hasFrames && !SystemMotion.IsReduced);
            RequestFrame();
        }
    }

    #endregion

    #region Private Methods

    private void RequestFrame()
    {
        // Only one frame at a time, no matter how fast new points arrive.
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
        InvalidateVisual();
        RequestFrame();
    }

    #endregion
}
