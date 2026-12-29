using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>Shows the values below the mouse in front of the chart, with a line and a dot on each curve.</summary>
internal sealed class ChartPointer : Control
{
    #region Constants

    private const double DotRadius = 4;
    private const double RingWidth = 2;
    private const double FontSize = 13;
    private const double SampleWidth = 20;
    private const double SampleLineWidth = 2;
    private const double RowHeight = 20;
    private const double Distance = 14;
    private const double Gap = 8;
    private const double ValueGap = 16;
    private const double CornerRadius = 8;

    #endregion

    #region Fields

    public static readonly StyledProperty<ChartSurface?> ChartProperty = AvaloniaProperty.Register<ChartPointer, ChartSurface?>(nameof(Chart));

    private static readonly Thickness Padding = new(11, 9);

    private static readonly BoxShadows Shadow = BoxShadows.Parse("0 6 18 0 #30000000");

    #endregion

    #region Properties

    /// <summary>The chart behind this control, which has the same size.</summary>
    public ChartSurface? Chart
    {
        get => GetValue(ChartProperty);
        set => SetValue(ChartProperty, value);
    }

    #endregion

    #region Constructors

    public ChartPointer()
    {
        IsHitTestVisible = false;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        if (Chart is not { Frame: { } frame, Readout: { } readout })
        {
            return;
        }

        var x = Math.Round(readout.Pointer.X) + (1d / 2);
        context.DrawLine(new Pen(FindBrush("MutedTextBrush")), new Point(x, frame.Plot.Top), new Point(x, frame.Plot.Bottom));
        var ring = new Pen(FindBrush("CardBrush"), RingWidth);

        foreach (var (quantity, _) in readout.Values)
        {
            if (frame.Reduce(quantity).FindY((float)x) is { } y && y >= frame.Plot.Top && y <= frame.Plot.Bottom)
            {
                context.DrawEllipse(FindBrush(quantity.BrushKey), ring, new Point(x, y), DotRadius, DotRadius);
            }
        }

        DrawValues(context, frame, readout);
    }

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ChartProperty)
        {
            var (oldChart, newChart) = change.GetOldAndNewValue<ChartSurface?>();
            oldChart?.ReadoutChanged -= OnReadoutChanged;
            newChart?.ReadoutChanged += OnReadoutChanged;
            InvalidateVisual();
        }
    }

    #endregion

    #region Private Methods

    private void DrawValues(DrawingContext context, ChartFrame frame, ChartReadout readout)
    {
        var culture = frame.Texts.Culture;
        var time = CreateText($"{readout.Time} h", culture, "MutedTextBrush", FontWeight.Normal);
        var rows = readout.Values
            .Select(row => (
                row.Quantity,
                Name: CreateText(frame.Texts.Names[row.Quantity], culture, "TextBrush", FontWeight.Normal),
                Value: CreateText(row.Quantity.FormatRange(row.Value, culture, frame.TemperatureUnit), culture, "TextBrush", FontWeight.SemiBold)))
            .ToArray();
        var note = readout.BlockDuration is { } duration
            ? CreateText(string.Format(culture, frame.Texts.ThinnedOut, duration), culture, "MutedTextBrush", FontWeight.Normal)
            : null;
        var nameWidth = rows.Select(row => row.Name.Width).DefaultIfEmpty().Max();
        var valueWidth = rows.Select(row => row.Value.Width).DefaultIfEmpty().Max();
        var contentWidth = new[] { time.Width, SampleWidth + Gap + nameWidth + ValueGap + valueWidth, note?.Width ?? 0 }.Max();
        var size = new Size(contentWidth, (rows.Length + (note is null ? 1 : 2)) * RowHeight).Inflate(Padding);
        var box = new Rect(FindPosition(frame.Plot, readout.Pointer, size), size);
        context.DrawRectangle(FindBrush("FieldBrush"), new Pen(FindBrush("LineBrush")), new RoundedRect(box, CornerRadius), Shadow);

        var content = box.Deflate(Padding);
        var top = content.Top;
        context.DrawText(time, new Point(content.Left, top + ((RowHeight - time.Height) / 2)));

        foreach (var (quantity, name, value) in rows)
        {
            top += RowHeight;
            var middle = top + (RowHeight / 2);
            var pen = LineSample.CreatePen(quantity, FindBrush(quantity.BrushKey), SampleLineWidth);
            context.DrawLine(pen, new Point(content.Left, middle), new Point(content.Left + SampleWidth, middle));
            context.DrawText(name, new Point(content.Left + SampleWidth + Gap, middle - (name.Height / 2)));
            context.DrawText(value, new Point(content.Right - value.Width, middle - (value.Height / 2)));
        }

        if (note is not null)
        {
            context.DrawText(note, new Point(content.Left, content.Bottom - ((RowHeight + note.Height) / 2)));
        }
    }

    /// <summary>Returns a position next to the mouse, on the side that has enough room.</summary>
    private static Point FindPosition(Rect plot, Point pointer, Size size)
    {
        var x = pointer.X + Distance;
        var y = pointer.Y + Distance;

        return new Point(
            x + size.Width > plot.Right ? Math.Max(0, pointer.X - Distance - size.Width) : x,
            Math.Max(0, Math.Min(y, plot.Bottom - size.Height)));
    }

    private FormattedText CreateText(string text, CultureInfo culture, string brush, FontWeight weight)
    {
        var typeface = new Typeface(GetValue(TextBlock.FontFamilyProperty), weight: weight);

        return new FormattedText(text, culture, FlowDirection.LeftToRight, typeface, FontSize, FindBrush(brush));
    }

    private IBrush? FindBrush(string key) => this.TryFindResource(key, ActualThemeVariant, out var resource) ? resource as IBrush : null;

    private void OnReadoutChanged(object? sender, EventArgs e) => InvalidateVisual();

    #endregion
}
