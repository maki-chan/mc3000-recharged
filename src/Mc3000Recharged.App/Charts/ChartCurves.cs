using Mc3000Recharged.App.Enums;
using ScottPlot;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The curves of all visible quantities, with their names at the end. Those of ScottPlot look like stairs with values that hardly
/// change, and get slow with many readings.
/// </summary>
internal sealed class ChartCurves : IPlottable
{
    #region Constants

    private const float LineWidth = 2.2f;

    /// <summary>A line at the upper or lower edge may be drawn completely.</summary>
    private const float ClipMargin = 3;

    private const float NameDistance = 8;
    private const float NameHeight = 15;

    /// <summary>From the middle of a line of text to its baseline.</summary>
    private const float BaselineOffset = 4;

    #endregion

    #region Properties

    public bool IsVisible { get; set; } = true;

    public IAxes Axes { get; set; } = new Axes();

    public IEnumerable<LegendItem> LegendItems => [];

    /// <summary>What to draw next. Null before the first time.</summary>
    internal ChartFrame? Frame { get; set; }

    #endregion

    #region Public Methods

    public AxisLimits GetAxisLimits() => AxisLimits.NoLimits;

    public void Render(RenderPack rp)
    {
        if (Frame is not { } frame)
        {
            return;
        }

        var curves = QuantityExtensions.Each
            .Where(frame.Ranges.ContainsKey)
            .Select(quantity => (Quantity: quantity, Curve: frame.Reduce(quantity)))
            .ToArray();

        // Otherwise, the names and one half of a line at the upper or lower edge would be cut off.
        rp.CanvasState.DisableClipping();
        var clip = SKRect.Create((float)frame.Plot.X, (float)frame.Plot.Y, (float)frame.Plot.Width, (float)frame.Plot.Height);
        clip.Inflate(0, ClipMargin);
        rp.Canvas.Save();
        rp.Canvas.ClipRect(clip);

        // The first quantity is the most important one, so it is drawn on top of the others.
        foreach (var (quantity, curve) in curves.Reverse())
        {
            DrawCurve(rp.Canvas, frame, quantity, curve);
        }

        rp.Canvas.Restore();
        DrawNames(rp.Canvas, frame, curves);
    }

    #endregion

    #region Private Methods

    private static void DrawCurve(SKCanvas canvas, ChartFrame frame, Quantity quantity, ReducedCurve curve)
    {
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.IsStroke = true;
        paint.Color = frame.Colors.Quantities[quantity];
        paint.StrokeWidth = LineWidth;
        paint.StrokeJoin = SKStrokeJoin.Round;
        var origin = frame.GetArea(quantity).GetX(0);

        foreach (var part in curve.Parts)
        {
            using var path = new SKPath();
            path.AddPoly([.. part], close: false);

            // A single point would be invisible.
            if (part.Count == 1)
            {
                path.RLineTo(LineWidth, 0);
            }

            // The dashes move together with the curve, no matter where its visible part begins.
            using var dashes = quantity.CreateDashEffect(part[0].X - origin);
            paint.StrokeCap = dashes is null ? SKStrokeCap.Round : SKStrokeCap.Butt;
            paint.PathEffect = dashes;
            canvas.DrawPath(path, paint);
        }
    }

    /// <summary>Writes the names next to the latest values, but only if there is enough room for all of them.</summary>
    private static void DrawNames(SKCanvas canvas, ChartFrame frame, IEnumerable<(Quantity Quantity, ReducedCurve Curve)> curves)
    {
        using var font = ChartFonts.CreateSemiBold();
        var names = curves
            .Where(curve => curve.Curve.End is not null)
            .Select(curve => (Text: frame.Texts.Names[curve.Quantity], End: curve.Curve.End.GetValueOrDefault()))
            .OrderBy(name => name.End.Y)
            .ToArray();
        var plot = frame.Plot;

        if (names.Any(name => name.End.X + NameDistance + font.MeasureText(name.Text) > plot.Right))
        {
            return;
        }

        var positions = Spread([.. names.Select(name => name.End.Y)], (float)plot.Top, (float)plot.Bottom);
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.Color = frame.Colors.Text;

        for (var index = 0; index < names.Length; index++)
        {
            canvas.DrawText(names[index].Text, names[index].End.X + NameDistance, positions[index] + BaselineOffset, font, paint);
        }
    }

    /// <summary>Moves names apart that would overlap.</summary>
    /// <param name="positions">In ascending order.</param>
    /// <param name="top">The lowest allowed position.</param>
    /// <param name="bottom">The highest allowed position.</param>
    private static float[] Spread(float[] positions, float top, float bottom)
    {
        var next = top;

        for (var index = 0; index < positions.Length; index++)
        {
            positions[index] = Math.Max(positions[index], next);
            next = positions[index] + NameHeight;
        }

        next = bottom;

        for (var index = positions.Length - 1; index >= 0; index--)
        {
            positions[index] = Math.Min(positions[index], next);
            next = positions[index] - NameHeight;
        }

        return positions;
    }

    #endregion
}
