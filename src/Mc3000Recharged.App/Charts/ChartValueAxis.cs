using Mc3000Recharged.App.Enums;
using ScottPlot;
using ScottPlot.AxisPanels;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>A vertical axis, with the unit and a sample of the line above it.</summary>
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

    internal string Unit { get; set; } = string.Empty;

    internal SKColor LineColor { get; set; }

    /// <summary>For the sample of the line. If each slot has its own color, the sample only shows the kind of the line.</summary>
    internal SKColor SampleColor { get; set; }

    internal SKColor TextColor { get; set; }

    internal SKColor UnitColor { get; set; }

    #endregion

    #region Public Methods

    public override float Measure(Paint paint) => IsVisible ? ChartFrame.AxisWidth : 0;

    public override void Render(RenderPack rp, float size, float offset)
    {
        if (!IsVisible)
        {
            return;
        }

        var isLeft = edge == Edge.Left;
        var x = isLeft ? rp.DataRect.Left - offset : rp.DataRect.Right + offset;
        var direction = isLeft ? -1 : 1;
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.Color = TextColor;
        using var font = ChartFonts.CreateRegular();

        foreach (var tick in TickGenerator.Ticks)
        {
            var baseline = GetPixel(tick.Position, rp.DataRect) + BaselineOffset;
            rp.Canvas.DrawText(tick.Label, x + (direction * LabelDistance), baseline, isLeft ? SKTextAlign.Right : SKTextAlign.Left, font, paint);
        }

        paint.Color = LineColor;
        paint.StrokeWidth = LineWidth;
        paint.StrokeCap = SKStrokeCap.Round;
        rp.Canvas.DrawLine(x, rp.DataRect.Top, x, rp.DataRect.Bottom, paint);
        DrawUnit(rp.Canvas, x + (direction * UnitDistance), rp.DataRect.Top, paint);
    }

    #endregion

    #region Private Methods

    private void DrawUnit(SKCanvas canvas, float center, float bottom, SKPaint paint)
    {
        using var font = ChartFonts.CreateSemiBold();
        paint.Color = UnitColor;
        canvas.DrawText(Unit, center, bottom - UnitHeight, SKTextAlign.Center, font, paint);

        using var dashes = quantity.CreateDashEffect();
        paint.Color = SampleColor;
        paint.IsStroke = true;
        paint.StrokeWidth = SampleWidth;
        paint.StrokeCap = SKStrokeCap.Butt;
        paint.PathEffect = dashes;
        canvas.DrawLine(center - (SampleLength / 2), bottom - SampleHeight, center + (SampleLength / 2), bottom - SampleHeight, paint);
    }

    #endregion
}
