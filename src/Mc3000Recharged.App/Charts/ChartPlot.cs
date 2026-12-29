using Mc3000Recharged.App.Enums;
using ScottPlot;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>Draws a chart with ScottPlot, which supplies the layout, the scaling and the grid. Only one thread at a time can use it.</summary>
internal sealed class ChartPlot
{
    #region Fields

    private readonly Lock _sync = new();
    private readonly Plot _plot = new();
    private readonly ChartTimeAxis _timeAxis = new();
    private readonly Dictionary<Quantity, ChartValueAxis> _valueAxes = [];
    private readonly ChartCurves _curves = new();

    #endregion

    #region Constructors

    internal ChartPlot()
    {
        _plot.FigureBackground.Color = Colors.Transparent;
        _plot.DataBackground.Color = Colors.Transparent;
        _plot.Axes.Remove(Edge.Bottom);
        _plot.Axes.Remove(Edge.Left);
        _plot.Axes.Remove(Edge.Right);
        _plot.Axes.Top.IsVisible = false;
        _plot.Axes.AddXAxis(_timeAxis);

        foreach (var quantity in QuantityExtensions.Each)
        {
            var axis = new ChartValueAxis(quantity, ChartFrame.LeftAxes.Contains(quantity) ? Edge.Left : Edge.Right);
            _valueAxes.Add(quantity, axis);
            _plot.Axes.AddYAxis(axis);
        }

        _plot.Grid.XAxis = _timeAxis;
        _plot.Grid.XAxisStyle.IsVisible = false;
        _curves.Axes = new Axes { XAxis = _timeAxis, YAxis = _valueAxes[Quantity.Voltage] };
        _plot.Add.Plottable(_curves);

        // The canvas belongs to the window and already contains what is behind the chart.
        _plot.RenderManager.ClearCanvasBeforeEachRender = false;

        // ScottPlot would draw again whenever an axis has changed, on top of the first result.
        _plot.RenderManager.RenderFinished += (_, _) => _plot.RenderManager.EnableRendering = false;
    }

    #endregion

    #region Internal Methods

    internal void Render(SKCanvas canvas, ChartFrame frame)
    {
        if (!frame.IsDrawable)
        {
            return;
        }

        lock (_sync)
        {
            Apply(frame);
            _plot.RenderManager.EnableRendering = true;
            _plot.Render(canvas, new PixelRect(0, (float)frame.Size.Width, (float)frame.Size.Height, 0));
        }
    }

    #endregion

    #region Private Methods

    private void Apply(ChartFrame frame)
    {
        _curves.Frame = frame;
        _timeAxis.Min = frame.Start;
        _timeAxis.Max = frame.End;
        _timeAxis.TextColor = frame.Colors.MutedText;
        using var paint = Paint.NewDisposablePaint();

        foreach (var (quantity, axis) in _valueAxes)
        {
            axis.IsVisible = frame.Ranges.TryGetValue(quantity, out var range);
            axis.Unit = quantity.GetUnit(frame.TemperatureUnit);
            axis.LineColor = frame.HasSlotColors ? frame.Colors.Grid : frame.Colors.Quantities[quantity];
            axis.SampleColor = frame.HasSlotColors ? frame.Colors.MutedText : frame.Colors.Quantities[quantity];
            axis.TextColor = frame.Colors.MutedText;
            axis.UnitColor = frame.Colors.Text;

            // Hidden axes keep a range too, because ScottPlot would look for one.
            axis.Min = range.Lowest;
            axis.Max = axis.IsVisible ? range.Highest : 1;
            axis.TickGenerator = axis.IsVisible ? new ValueTicks(quantity, range.Step, frame.Texts.Culture) : new ScottPlot.TickGenerators.EmptyTickGenerator();

            // ScottPlot would only do this for the axis of the first curve.
            axis.RegenerateTicks(new PixelLength((float)frame.Plot.Height), paint);
        }

        // All automatic axes have their labels at the same lines, so the grid can belong to any of them.
        var gridAxis = QuantityExtensions.Each.FirstOrDefault(frame.Ranges.ContainsKey);
        _plot.Grid.IsVisible = gridAxis != Quantity.None;
        _plot.Grid.YAxis = _valueAxes[gridAxis == Quantity.None ? Quantity.Voltage : gridAxis];
        _plot.Grid.MajorLineColor = Color.FromSKColor(frame.Colors.Grid);
        _plot.Grid.MajorLineWidth = 1;

        var plot = frame.Plot;
        _plot.Layout.Fixed(new PixelRect((float)plot.Left, (float)plot.Right, (float)plot.Bottom, (float)plot.Top));
    }

    #endregion
}
