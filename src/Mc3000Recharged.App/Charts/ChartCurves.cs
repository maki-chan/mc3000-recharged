using Mc3000Recharged.App.Enums;
using ScottPlot;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The curves of all visible slots and quantities, with their names at the end. Those of ScottPlot look like stairs with values that hardly
/// change, and get slow with many readings.
/// </summary>
internal sealed class ChartCurves : IPlottable
{
    #region Constants

    private const float LineWidth = 2.2f;
    private const float HighlightedLineWidth = 3;

    /// <summary>For the curves of all other slots if one is highlighted.</summary>
    private const byte PaleAlpha = 50;

    /// <summary>A line at the upper or lower edge may be drawn completely.</summary>
    private const float ClipMargin = 3;

    private const float NameDistance = 8;
    private const float NameHeight = 15;

    /// <summary>The width of the line around a name that is in front of a curve.</summary>
    private const float HaloWidth = 5;

    /// <summary>From the middle of a line of text to its baseline.</summary>
    private const float BaselineOffset = 4;

    /// <summary>
    /// If all curves together are longer, triangles are faster than lines. In pixels. Usual curves are much shorter.
    /// </summary>
    private const float MaximumLineLength = 40_000;

    /// <summary>With more dashes, the longest curves have none. They go up and down so often that nobody could see them.</summary>
    private const int MaximumDashCount = 20_000;

    /// <summary>How much higher or lower the curves of the last frame may be drawn, before the thickness of the lines looks wrong.</summary>
    private const double MaximumStretch = 1.35;

    #endregion

    #region Fields

    private readonly DashMemory _dashes = new();
    private ChartFrame? _meshFrame;

    /// <summary>The curves of the last frame. Empty if they are drawn as lines.</summary>
    private IReadOnlyList<CurveMesh> _meshes = [];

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

        var curves = frame.SlotsWithValues
            .SelectMany(slot => QuantityExtensions.Each.Where(frame.Ranges.ContainsKey).Select(quantity => (Slot: slot, Quantity: quantity)))
            .ToArray();

        // Otherwise, the names and one half of a line at the upper or lower edge would be cut off.
        rp.CanvasState.DisableClipping();
        var clip = SKRect.Create((float)frame.Plot.X, (float)frame.Plot.Y, (float)frame.Plot.Width, (float)frame.Plot.Height);
        clip.Inflate(0, ClipMargin);
        rp.Canvas.Save();
        rp.Canvas.ClipRect(clip);

        // The highlighted slot is drawn last. Of the others, the first curve is the most important one.
        DrawCurves(rp.Canvas, frame, [.. curves.Reverse().OrderBy(curve => curve.Slot.Index == frame.HighlightedSlot)]);

        rp.Canvas.Restore();
        DrawNames(rp.Canvas, frame, curves);
    }

    #endregion

    #region Private Methods

    private void DrawCurves(SKCanvas canvas, ChartFrame frame, IReadOnlyList<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        // While the chart slides or the window gets another size, stretched curves are good enough. Nothing could keep up otherwise.
        if (_meshes.Count > 0 && _meshFrame is { } drawn && frame.IsResizing && frame.IsStretched(drawn, MaximumStretch))
        {
            canvas.Save();
            canvas.Translate(0, (float)frame.Plot.Top);
            canvas.Scale(1, (float)(frame.Plot.Height / drawn.Plot.Height));
            canvas.Translate(0, -(float)drawn.Plot.Top);
            DrawMeshes(canvas);
            canvas.Restore();

            return;
        }

        // The same frame is drawn again whenever something moves above it, for example the values below the mouse.
        if (!ReferenceEquals(_meshFrame, frame))
        {
            DisposeMeshes();
            _meshFrame = frame;
            frame.ReduceAll(curves);
            _dashes.Follow(frame, curves);
            _meshes = CreateMeshes(frame, curves);
        }

        if (_meshes.Count == 0)
        {
            foreach (var (slot, quantity) in curves)
            {
                DrawCurve(canvas, frame, slot, quantity, _dashes.GetOffsets(slot, quantity));
            }
        }

        DrawMeshes(canvas);
    }

    private void DrawMeshes(SKCanvas canvas)
    {
        foreach (var mesh in _meshes)
        {
            mesh.Draw(canvas);
        }
    }

    private void DisposeMeshes()
    {
        foreach (var mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes = [];
    }

    /// <summary>Returns nothing if the curves are simple enough for normal lines.</summary>
    private CurveMesh[] CreateMeshes(ChartFrame frame, IReadOnlyList<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        var lengths = curves.Select(curve => frame.Reduce(curve.Slot, curve.Quantity).Length).ToArray();

        if (lengths.Sum() <= MaximumLineLength)
        {
            return [];
        }

        var dashCounts = curves.Select((curve, index) => curve.Quantity.CountDashes(lengths[index])).ToArray();
        var limit = dashCounts.Sum() > MaximumDashCount ? MaximumDashCount / dashCounts.Count(count => count > 0) : int.MaxValue;
        var meshes = new CurveMesh[curves.Count];
        Parallel.For(0, curves.Count, index =>
        {
            var (slot, quantity) = curves[index];
            meshes[index] = CreateMesh(frame, slot, quantity, dashCounts[index] <= limit ? _dashes.GetOffsets(slot, quantity) : []);
        });

        return meshes;
    }

    /// <param name="frame">What to draw.</param>
    /// <param name="slot">The slot of the curve.</param>
    /// <param name="quantity">The quantity of the curve.</param>
    /// <param name="offsets">How much of the dashes has already passed at the beginning of each part. Empty for a solid line.</param>
    private static CurveMesh CreateMesh(ChartFrame frame, ChartSlot slot, Quantity quantity, IReadOnlyList<float> offsets)
    {
        var isHighlighted = slot.Index == frame.HighlightedSlot;
        var color = frame.GetColor(slot, quantity);
        var mesh = new CurveMesh(
            isHighlighted || frame.HighlightedSlot is null ? color : Mix(frame.Colors.Background, color),
            isHighlighted ? HighlightedLineWidth : LineWidth);
        var parts = frame.Reduce(slot, quantity).Parts;

        for (var index = 0; index < parts.Count; index++)
        {
            var part = parts[index];

            // A single point would be invisible.
            var points = part.Count > 1 ? part : [part[0], part[0] + new SKPoint(LineWidth, 0)];
            mesh.Add(points, offsets.Count > 0 ? quantity.Dashes : [], offsets.Count > 0 ? offsets[index] : 0);
        }

        mesh.Complete();

        return mesh;
    }

    /// <summary>Returns the opaque color that looks like a pale curve in front of the background.</summary>
    private static SKColor Mix(SKColor background, SKColor color)
    {
        const float share = PaleAlpha / (float)byte.MaxValue;

        return new SKColor(MixPart(background.Red, color.Red), MixPart(background.Green, color.Green), MixPart(background.Blue, color.Blue));

        static byte MixPart(byte first, byte second) => (byte)Math.Round(float.Lerp(first, second, share));
    }

    private static void DrawCurve(SKCanvas canvas, ChartFrame frame, ChartSlot slot, Quantity quantity, IReadOnlyList<float> offsets)
    {
        var isHighlighted = slot.Index == frame.HighlightedSlot;
        var color = frame.GetColor(slot, quantity);
        var width = isHighlighted ? HighlightedLineWidth : LineWidth;
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.IsStroke = true;
        paint.Color = isHighlighted || frame.HighlightedSlot is null ? color : color.WithAlpha(PaleAlpha);
        paint.StrokeWidth = width;
        paint.StrokeJoin = SKStrokeJoin.Round;
        var parts = frame.Reduce(slot, quantity).Parts;

        for (var index = 0; index < parts.Count; index++)
        {
            var part = parts[index];
            using var path = new SKPath();
            path.AddPoly([.. part], close: false);

            // A single point would be invisible.
            if (part.Count == 1)
            {
                path.RLineTo(width, 0);
            }

            using var dashes = quantity.CreateDashEffect(offsets.Count > 0 ? offsets[index] : 0);
            paint.StrokeCap = dashes is null ? SKStrokeCap.Round : SKStrokeCap.Butt;
            paint.PathEffect = dashes;
            canvas.DrawPath(path, paint);
        }
    }

    /// <summary>
    /// Writes the names next to the latest values, but only if there is enough room for all of them. Those of a highlighted slot are
    /// always visible, if necessary in front of its curves.
    /// </summary>
    private static void DrawNames(SKCanvas canvas, ChartFrame frame, IReadOnlyCollection<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        using var font = ChartFonts.CreateSemiBold();
        var names = FindNames(frame, curves)
            .Select(name => (name.Text, frame.Reduce(name.Slot, name.Quantity).End))
            .Where(name => name.End is not null)
            .Select(name => (name.Text, End: name.End.GetValueOrDefault()))
            .OrderBy(name => name.End.Y)
            .ToArray();
        var plot = frame.Plot;
        var hasRoom = names.All(name => name.End.X + NameDistance + font.MeasureText(name.Text) <= plot.Right);

        if (!hasRoom && frame.HighlightedSlot is null)
        {
            return;
        }

        var positions = Spread([.. names.Select(name => name.End.Y)], (float)plot.Top, (float)plot.Bottom);
        using var paint = new SKPaint();
        paint.IsAntialias = true;

        for (var index = 0; index < names.Length; index++)
        {
            var (text, end) = names[index];
            var point = hasRoom
                ? new SKPoint(end.X + NameDistance, positions[index] + BaselineOffset)
                : new SKPoint(end.X - NameDistance - font.MeasureText(text), positions[index] + BaselineOffset);

            if (!hasRoom)
            {
                paint.Color = frame.Colors.Background;
                paint.IsStroke = true;
                paint.StrokeWidth = HaloWidth;
                paint.StrokeJoin = SKStrokeJoin.Round;
                canvas.DrawText(text, point.X, point.Y, font, paint);
                paint.IsStroke = false;
            }

            paint.Color = frame.Colors.Text;
            canvas.DrawText(text, point.X, point.Y, font, paint);
        }
    }

    /// <summary>
    /// Decides which curves need a name. With several slots and quantities, there would be too many of them, so only a highlighted slot
    /// has some then.
    /// </summary>
    private static IEnumerable<(ChartSlot Slot, Quantity Quantity, string Text)> FindNames(
        ChartFrame frame, IReadOnlyCollection<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        var slot = curves.Select(curve => curve.Slot).Distinct().Count() == 1 ? curves.First().Slot.Index : frame.HighlightedSlot;

        if (slot is not null)
        {
            return curves.Where(curve => curve.Slot.Index == slot).Select(curve => (curve.Slot, curve.Quantity, frame.Texts.Names[curve.Quantity]));
        }

        return frame.Ranges.Count == 1
            ? curves.Select(curve => (curve.Slot, curve.Quantity, frame.Texts.SlotNames[curve.Slot.Index]))
            : [];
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
