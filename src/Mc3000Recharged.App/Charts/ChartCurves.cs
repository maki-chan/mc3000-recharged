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

    /// <summary>For all other curves if some are highlighted.</summary>
    private const byte PaleAlpha = 50;

    /// <summary>A line at the upper or lower edge may be drawn completely.</summary>
    private const float ClipMargin = 3;

    private const float NameDistance = 8;

    /// <summary>Between a name and the axis at the right side.</summary>
    private const float NameMargin = 6;

    /// <summary>Fixed names begin with a dot in the color of their curve, because the ends of several curves can be close together.</summary>
    private const float DotRadius = 3.5f;

    /// <summary>From the left side of the dot to the text.</summary>
    private const float DotWidth = 12;

    /// <summary>The background of a name is this much wider at both sides.</summary>
    private const float NamePadding = 3;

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
    private IReadOnlyList<(ChartSlot Slot, Quantity Quantity, CurveMesh Mesh)> _meshes = [];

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

        // The highlighted curves are drawn last. Of the others, the first curve is the most important one.
        DrawCurves(rp.Canvas, frame, [.. curves.Reverse().OrderBy(curve => frame.IsHighlighted(curve.Slot, curve.Quantity))]);

        // The values next to stacked fields or above them already say what the curves are.
        if (!frame.IsStacked)
        {
            DrawNames(rp.Canvas, frame, curves);
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns how much room the longest of these names needs behind a curve, in pixels.</summary>
    internal static float MeasureNames(IEnumerable<string> names)
    {
        using var font = ChartFonts.CreateSemiBold();

        return NameDistance + DotWidth + names.Max(name => font.MeasureText(name)) + NameMargin;
    }

    #endregion

    #region Private Methods

    private void DrawCurves(SKCanvas canvas, ChartFrame frame, IReadOnlyList<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        // While the chart slides or the window gets another size, stretched curves are good enough. Nothing could keep up otherwise.
        if (_meshes.Count > 0 && _meshFrame is { } drawn && frame.IsResizing && frame.IsStretched(drawn, MaximumStretch))
        {
            DrawMeshes(canvas, frame, drawn);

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
                canvas.Save();
                Clip(canvas, frame, slot, quantity);
                DrawCurve(canvas, frame, slot, quantity, _dashes.GetOffsets(slot, quantity));
                canvas.Restore();
            }
        }

        DrawMeshes(canvas, frame, frame);
    }

    /// <param name="canvas">Where to draw.</param>
    /// <param name="frame">What to draw now.</param>
    /// <param name="drawn">The frame that the triangles were created for. They are stretched if its fields have another height.</param>
    private void DrawMeshes(SKCanvas canvas, ChartFrame frame, ChartFrame drawn)
    {
        foreach (var (slot, quantity, mesh) in _meshes)
        {
            var (field, before) = (frame.GetField(slot, quantity), drawn.GetField(slot, quantity));
            canvas.Save();
            Clip(canvas, frame, slot, quantity);
            canvas.Translate(0, (float)field.Top);
            canvas.Scale(1, (float)(field.Height / before.Height));
            canvas.Translate(0, -(float)before.Top);
            mesh.Draw(canvas);
            canvas.Restore();
        }
    }

    /// <summary>Leaves out everything above and below the field of a curve.</summary>
    private static void Clip(SKCanvas canvas, ChartFrame frame, ChartSlot slot, Quantity quantity)
    {
        var field = frame.GetField(slot, quantity);
        var clip = SKRect.Create((float)field.X, (float)field.Y, (float)field.Width, (float)field.Height);
        clip.Inflate(0, ClipMargin);
        canvas.ClipRect(clip);
    }

    private void DisposeMeshes()
    {
        foreach (var (_, _, mesh) in _meshes)
        {
            mesh.Dispose();
        }

        _meshes = [];
    }

    /// <summary>Returns nothing if the curves are simple enough for normal lines.</summary>
    private (ChartSlot Slot, Quantity Quantity, CurveMesh Mesh)[] CreateMeshes(
        ChartFrame frame, IReadOnlyList<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        var lengths = curves.Select(curve => frame.Reduce(curve.Slot, curve.Quantity).Length).ToArray();

        if (lengths.Sum() <= MaximumLineLength)
        {
            return [];
        }

        var dashCounts = curves
            .Select((curve, index) => _dashes.GetOffsets(curve.Slot, curve.Quantity).Count > 0 ? curve.Quantity.CountDashes(lengths[index]) : 0)
            .ToArray();
        var limit = dashCounts.Sum() > MaximumDashCount ? MaximumDashCount / dashCounts.Count(count => count > 0) : int.MaxValue;
        var meshes = new (ChartSlot Slot, Quantity Quantity, CurveMesh Mesh)[curves.Count];
        Parallel.For(0, curves.Count, index =>
        {
            var (slot, quantity) = curves[index];
            meshes[index] = (slot, quantity, CreateMesh(frame, slot, quantity, dashCounts[index] <= limit ? _dashes.GetOffsets(slot, quantity) : []));
        });

        return meshes;
    }

    /// <param name="frame">What to draw.</param>
    /// <param name="slot">The slot of the curve.</param>
    /// <param name="quantity">The quantity of the curve.</param>
    /// <param name="offsets">How much of the dashes has already passed at the beginning of each part. Empty for a solid line.</param>
    private static CurveMesh CreateMesh(ChartFrame frame, ChartSlot slot, Quantity quantity, IReadOnlyList<float> offsets)
    {
        var color = frame.GetColor(slot, quantity);
        var mesh = new CurveMesh(
            frame.IsPale(slot, quantity) ? Mix(frame.Colors.Background, color) : color,
            frame.IsHighlighted(slot, quantity) ? HighlightedLineWidth : LineWidth);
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
        var color = frame.GetColor(slot, quantity);
        var width = frame.IsHighlighted(slot, quantity) ? HighlightedLineWidth : LineWidth;
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.IsStroke = true;
        paint.Color = frame.IsPale(slot, quantity) ? color.WithAlpha(PaleAlpha) : color;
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

            using var dashes = offsets.Count > 0 ? quantity.CreateDashEffect(offsets[index]) : null;
            paint.StrokeCap = dashes is null ? SKStrokeCap.Round : SKStrokeCap.Butt;
            paint.PathEffect = dashes;
            canvas.DrawPath(path, paint);
        }
    }

    /// <summary>
    /// Writes the names next to the latest values, but usually only if there is enough room for all of them. Those of highlighted curves
    /// are always visible, if necessary in front of them.
    /// </summary>
    private static void DrawNames(SKCanvas canvas, ChartFrame frame, IReadOnlyCollection<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        using var font = ChartFonts.CreateSemiBold();
        var names = FindNames(frame, curves)
            .Select(name => (name.Text, Color: frame.GetColor(name.Slot, name.Quantity), frame.Reduce(name.Slot, name.Quantity).End))
            .Where(name => name.End is not null)
            .Select(name => (name.Text, name.Color, End: name.End.GetValueOrDefault()))
            .OrderBy(name => name.End.Y)
            .ToArray();
        var plot = frame.Plot;
        var dotWidth = frame.HasFixedNames ? DotWidth : 0;
        var hasRoom = names.All(name => name.End.X + NameDistance + dotWidth + font.MeasureText(name.Text) <= plot.Right);

        if (!hasRoom && frame.Highlight is null && !frame.HasFixedNames)
        {
            return;
        }

        var labels = names.Select(name => CreateLabel(name.Text, name.Color, name.End)).ToArray();
        var positions = NameLayout.Spread(
            [.. labels.Zip(names, (label, name) => new NamePosition(label.Left, label.Left + label.Width, name.End.Y))], (float)plot.Top, (float)plot.Bottom);
        using var paint = new SKPaint();
        paint.IsAntialias = true;

        // First, because the background of a name must not cover the one above it.
        foreach (var (label, y) in labels.Zip(positions).Where(item => !item.First.IsBehind || frame.HasFixedNames))
        {
            // Another curve can be at the same place. Between the words, it would still be visible with only a border around the letters.
            paint.Color = frame.Colors.Background;
            canvas.DrawRect(label.Left - NamePadding, y - (NameLayout.Height / 2), label.Width + (2 * NamePadding), NameLayout.Height, paint);
        }

        foreach (var (label, y) in labels.Zip(positions))
        {
            paint.Color = frame.Colors.Text;
            canvas.DrawText(label.Text, label.Left + dotWidth, y + BaselineOffset, font, paint);

            if (frame.HasFixedNames)
            {
                paint.Color = label.Color;
                canvas.DrawCircle(label.Left + DotRadius, y, DotRadius, paint);
            }
        }

        (string Text, SKColor Color, float Left, float Width, bool IsBehind) CreateLabel(string text, SKColor color, SKPoint end)
        {
            var width = dotWidth + font.MeasureText(text);

            // With fixed names, some curves can end earlier than others. Their names stay behind them.
            var isBehind = hasRoom || (frame.HasFixedNames && end.X + NameDistance + width <= plot.Right);

            return (text, color, isBehind ? end.X + NameDistance : end.X - NameDistance - width, width, isBehind);
        }
    }

    /// <summary>
    /// Decides which curves need a name. With several slots and quantities, there would be too many of them, so only highlighted curves
    /// have some then, unless the names are fixed. What all of them have in common is not repeated.
    /// </summary>
    private static IEnumerable<(ChartSlot Slot, Quantity Quantity, string Text)> FindNames(
        ChartFrame frame, IReadOnlyCollection<(ChartSlot Slot, Quantity Quantity)> curves)
    {
        var hasSeveralSlots = frame.SlotsWithValues.Count > 1;
        var hasSeveralQuantities = frame.Ranges.Count > 1;

        if (frame.Highlight is not { } highlight)
        {
            if (!hasSeveralSlots || !hasSeveralQuantities)
            {
                return curves.Select(curve => CreateName(curve, hasSeveralSlots));
            }

            // One name for each slot is enough, because all of its curves have the same color.
            return frame.HasFixedNames ? curves.DistinctBy(curve => curve.Slot).Select(curve => CreateName(curve, isSlot: true)) : [];
        }

        var highlighted = curves.Where(curve => highlight.Contains(curve.Slot.Index, curve.Quantity));

        if (highlight is { Slot: not null, Quantity: not null } && hasSeveralSlots && hasSeveralQuantities)
        {
            return highlighted.Select(curve => (
                curve.Slot, curve.Quantity, $"{frame.Texts.SlotNames[curve.Slot.Index]} · {frame.Texts.Names[curve.Quantity]}"));
        }

        return highlighted.Select(curve => CreateName(curve, hasSeveralSlots && (highlight.Slot is null || !hasSeveralQuantities)));

        (ChartSlot Slot, Quantity Quantity, string Text) CreateName((ChartSlot Slot, Quantity Quantity) curve, bool isSlot)
        {
            return (curve.Slot, curve.Quantity, isSlot ? frame.Texts.SlotNames[curve.Slot.Index] : frame.Texts.Names[curve.Quantity]);
        }
    }

    #endregion
}
