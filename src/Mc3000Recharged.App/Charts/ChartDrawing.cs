using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;

namespace Mc3000Recharged.App.Charts;

/// <summary>Draws a chart directly on the canvas of the window, in the thread that draws the user interface.</summary>
internal sealed class ChartDrawing(ChartPlot plot, ChartFrame frame) : ICustomDrawOperation
{
    #region Fields

    private readonly ChartPlot _plot = plot;
    private readonly ChartFrame _frame = frame;

    #endregion

    #region Properties

    public Rect Bounds => new(_frame.Size);

    #endregion

    #region Public Methods

    public bool Equals(ICustomDrawOperation? other) => other is ChartDrawing drawing && drawing._plot == _plot && ReferenceEquals(drawing._frame, _frame);

    public bool HitTest(Point p) => Bounds.Contains(p);

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
        {
            return;
        }

        using var lease = feature.Lease();
        _plot.Render(lease.SkCanvas, _frame);
    }

    /// <summary>There is nothing to release. The plot belongs to the control.</summary>
    public void Dispose()
    {
    }

    #endregion
}
