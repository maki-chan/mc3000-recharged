using ScottPlot;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>The horizontal lines behind the curves. The grid of ScottPlot can only belong to one axis.</summary>
internal sealed class ChartGrid(IReadOnlyCollection<ChartValueAxis> valueAxes) : IPlottable
{
    #region Constants

    private const float LineWidth = 1;

    #endregion

    #region Properties

    public bool IsVisible { get; set; } = true;

    public IAxes Axes { get; set; } = new Axes();

    public IEnumerable<LegendItem> LegendItems => [];

    internal SKColor Color { get; set; }

    #endregion

    #region Public Methods

    public AxisLimits GetAxisLimits() => AxisLimits.NoLimits;

    public void Render(RenderPack rp)
    {
        // Otherwise, one half of the lines at the edges would be cut off.
        rp.CanvasState.DisableClipping();
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.IsStroke = true;
        paint.StrokeWidth = LineWidth;
        paint.Color = Color;

        foreach (var axis in valueAxes.Where(axis => axis is { IsVisible: true, HasGrid: true }))
        {
            foreach (var (field, tick) in axis.Fields.SelectMany(field => axis.TickGenerator.Ticks.Select(tick => (field, tick))))
            {
                var y = axis.GetPixel(tick.Position, field);
                rp.Canvas.DrawLine(field.Left, y, field.Right, y, paint);
            }
        }
    }

    #endregion
}
