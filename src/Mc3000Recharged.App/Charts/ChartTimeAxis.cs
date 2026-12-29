using ScottPlot;
using ScottPlot.AxisPanels;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>The horizontal axis, which only consists of labels.</summary>
internal sealed class ChartTimeAxis : XAxisBase
{
    #region Constants

    private const float LabelOffset = 20;

    #endregion

    #region Properties

    public override Edge Edge => Edge.Bottom;

    internal SKColor TextColor { get; set; }

    #endregion

    #region Constructors

    internal ChartTimeAxis() => TickGenerator = new TimeTicks();

    #endregion

    #region Public Methods

    public override float Measure(Paint paint) => ChartGeometry.TimeAxisHeight;

    public override void Render(RenderPack rp, float size, float offset)
    {
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.Color = TextColor;
        using var font = ChartFonts.CreateRegular();

        foreach (var tick in TickGenerator.Ticks)
        {
            rp.Canvas.DrawText(tick.Label, GetPixel(tick.Position, rp.DataRect), rp.DataRect.Bottom + LabelOffset, SKTextAlign.Center, font, paint);
        }
    }

    #endregion
}
