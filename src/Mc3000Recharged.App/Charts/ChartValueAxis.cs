using Mc3000Recharged.App.Enums;
using ScottPlot;
using ScottPlot.AxisPanels;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// A vertical axis, which is repeated at each field that has it. If a field has several axes, there is the unit and a sample of the line
/// above the first one. An axis that is alone has them next to the values.
/// </summary>
internal sealed class ChartValueAxis(Quantity quantity, Edge edge) : YAxisBase
{
    #region Constants

    private const float LineWidth = 1.5f;
    private const float LabelDistance = 9;

    /// <summary>From the middle of a line of text to its baseline.</summary>
    private const float BaselineOffset = 4;

    private const float UnitDistance = 20;
    private const float UnitHeight = 23;
    private const float SampleHeight = 15;
    private const float SampleLength = 20;
    private const float SampleWidth = 2;

    #endregion

    #region Properties

    public override Edge Edge => edge;

    /// <summary>True if the quantity has its own field. Then, the axis is always at the left and only consists of labels.</summary>
    internal bool IsAlone { get; set; }

    /// <summary>True if the sample shows the kind of the line. Otherwise, all lines are solid.</summary>
    internal bool HasDashes { get; set; }

    /// <summary>True if the lines behind the curves belong to this axis.</summary>
    internal bool HasGrid { get; set; }

    /// <summary>The rectangles for the curves of the quantity, from top to bottom.</summary>
    internal IReadOnlyList<PixelRect> Fields { get; set; } = [];

    internal string Unit { get; set; } = string.Empty;

    internal SKColor LineColor { get; set; }

    /// <summary>For the sample of the line. If each slot has its own color, the sample only shows the kind of the line.</summary>
    internal SKColor SampleColor { get; set; }

    internal SKColor TextColor { get; set; }

    internal SKColor UnitColor { get; set; }

    #endregion

    #region Public Methods

    public override float Measure(Paint paint) => IsVisible ? ChartGeometry.AxisWidth : 0;

    public override void Render(RenderPack rp, float size, float offset)
    {
        if (!IsVisible)
        {
            return;
        }

        var isLeft = IsAlone || edge == Edge.Left;
        var distance = IsAlone ? 0 : offset;
        var direction = isLeft ? -1 : 1;
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.StrokeWidth = LineWidth;
        paint.StrokeCap = SKStrokeCap.Round;
        using var font = ChartFonts.CreateRegular();

        foreach (var field in Fields)
        {
            var x = isLeft ? field.Left - distance : field.Right + distance;
            paint.Color = TextColor;

            foreach (var tick in TickGenerator.Ticks)
            {
                var baseline = GetPixel(tick.Position, field) + BaselineOffset;
                rp.Canvas.DrawText(tick.Label, x + (direction * LabelDistance), baseline, isLeft ? SKTextAlign.Right : SKTextAlign.Left, font, paint);
            }

            if (!IsAlone)
            {
                paint.Color = LineColor;
                rp.Canvas.DrawLine(x, field.Top, x, field.Bottom, paint);
            }
        }

        if (!IsAlone && Fields is [var first, ..])
        {
            DrawUnit(rp.Canvas, (isLeft ? first.Left - distance : first.Right + distance) + (direction * UnitDistance), first.Top, paint);
        }
    }

    #endregion

    #region Private Methods

    private void DrawUnit(SKCanvas canvas, float center, float bottom, SKPaint paint)
    {
        using var font = ChartFonts.CreateSemiBold();
        paint.Color = UnitColor;
        canvas.DrawText(Unit, center, bottom - UnitHeight, SKTextAlign.Center, font, paint);

        using var dashes = HasDashes ? quantity.CreateDashEffect() : null;
        paint.Color = SampleColor;
        paint.IsStroke = true;
        paint.StrokeWidth = SampleWidth;
        paint.StrokeCap = SKStrokeCap.Butt;
        paint.PathEffect = dashes;
        canvas.DrawLine(center - (SampleLength / 2), bottom - SampleHeight, center + (SampleLength / 2), bottom - SampleHeight, paint);
    }

    #endregion
}
