using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Mc3000Recharged.App.Enums;
using SkiaSharp;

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

        foreach (var (slot, quantity) in readout.Slots.SelectMany(slot => slot.Values.Select(value => (slot.Slot, value.Quantity))))
        {
            if (frame.Reduce(slot, quantity).FindY((float)x) is { } y && y >= frame.Plot.Top && y <= frame.Plot.Bottom)
            {
                context.DrawEllipse(CreateBrush(frame, slot, quantity), ring, new Point(x, y), DotRadius, DotRadius);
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

    /// <summary>
    /// Draws a table next to the mouse. With one slot, there is a row for each quantity. With several slots, there is a row for each of
    /// them, and a column for each quantity.
    /// </summary>
    private void DrawValues(DrawingContext context, ChartFrame frame, ChartReadout readout)
    {
        var culture = frame.Texts.Culture;
        var time = CreateText($"{readout.Time} h", culture, "MutedTextBrush", FontWeight.Normal);
        var units = frame.HasSlotColors && readout.Slots is [{ Values.Count: > 1 }, ..]
            ? readout.Slots[0].Values
                .Select(value => CreateText(value.Quantity.GetUnit(frame.TemperatureUnit), culture, "MutedTextBrush", FontWeight.Normal))
                .ToArray()
            : [];
        var rows = readout.Slots.SelectMany(slot => frame.HasSlotColors ? [CreateRow(frame, slot)] : CreateRows(frame, slot)).ToArray();
        var note = readout.BlockDuration is { } duration
            ? CreateText(string.Format(culture, frame.Texts.ThinnedOut, duration), culture, "MutedTextBrush", FontWeight.Normal)
            : null;
        var nameWidth = rows.Select(row => row.Name.Width).DefaultIfEmpty().Max();
        var widths = Enumerable.Range(0, rows.Select(row => row.Values.Count).DefaultIfEmpty().Max())
            .Select(column => rows.Select(row => row.Values[column].Width).Concat(units.Skip(column).Take(1).Select(unit => unit.Width)).Max())
            .ToArray();
        var contentWidth = new[] { time.Width, SampleWidth + Gap + nameWidth + widths.Sum(width => ValueGap + width), note?.Width ?? 0 }.Max();
        var lineCount = rows.Length + 1 + (units.Length > 0 ? 1 : 0) + (note is null ? 0 : 1);
        var size = new Size(contentWidth, lineCount * RowHeight).Inflate(Padding);
        var box = new Rect(FindPosition(frame.Plot, readout.Pointer, size), size);
        context.DrawRectangle(FindBrush("FieldBrush"), new Pen(FindBrush("LineBrush")), new RoundedRect(box, CornerRadius), Shadow);

        var content = box.Deflate(Padding);
        var middle = content.Top + (RowHeight / 2);
        context.DrawText(time, new Point(content.Left, middle - (time.Height / 2)));

        if (units.Length > 0)
        {
            middle += RowHeight;
            DrawCells(context, units, widths, new Point(content.Right, middle));
        }

        foreach (var (sample, name, values) in rows)
        {
            middle += RowHeight;
            context.DrawLine(sample, new Point(content.Left, middle), new Point(content.Left + SampleWidth, middle));
            context.DrawText(name, new Point(content.Left + SampleWidth + Gap, middle - (name.Height / 2)));
            DrawCells(context, values, widths, new Point(content.Right, middle));
        }

        if (note is not null)
        {
            context.DrawText(note, new Point(content.Left, content.Bottom - ((RowHeight + note.Height) / 2)));
        }
    }

    /// <summary>Draws the values of a row, aligned to the right side of their columns.</summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="cells">The text for each column.</param>
    /// <param name="widths">The width of each column.</param>
    /// <param name="end">The right end of the row, in the middle of its height.</param>
    private static void DrawCells(DrawingContext context, IReadOnlyList<FormattedText> cells, IReadOnlyList<double> widths, Point end)
    {
        var right = end.X;

        for (var column = cells.Count - 1; column >= 0; column--)
        {
            context.DrawText(cells[column], new Point(right - cells[column].Width, end.Y - (cells[column].Height / 2)));
            right -= widths[column] + ValueGap;
        }
    }

    /// <summary>Creates a row for each quantity of the only slot.</summary>
    private IEnumerable<(Pen Sample, FormattedText Name, IReadOnlyList<FormattedText> Values)> CreateRows(ChartFrame frame, SlotReadout slot)
    {
        return slot.Values.Select(value => (
            LineSample.CreatePen(value.Quantity, CreateBrush(frame, slot.Slot, value.Quantity), SampleLineWidth),
            CreateText(frame.Texts.Names[value.Quantity], frame.Texts.Culture, "TextBrush", FontWeight.Normal),
            CreateCells(frame, [value], hasUnit: true)));
    }

    /// <summary>Creates the row of one of several slots.</summary>
    private (Pen Sample, FormattedText Name, IReadOnlyList<FormattedText> Values) CreateRow(ChartFrame frame, SlotReadout slot)
    {
        return (
            new Pen(CreateBrush(frame, slot.Slot, Quantity.Voltage), SampleLineWidth),
            CreateText(frame.Texts.SlotNames[slot.Slot.Index], frame.Texts.Culture, "TextBrush", FontWeight.Normal),
            CreateCells(frame, slot.Values, hasUnit: slot.Values.Count == 1));
    }

    private IReadOnlyList<FormattedText> CreateCells(ChartFrame frame, IEnumerable<(Quantity Quantity, ValueBlock Value)> values, bool hasUnit)
    {
        var culture = frame.Texts.Culture;

        return
        [
            .. values.Select(value => CreateText(
                value.Quantity.FormatRange(value.Value, culture, frame.TemperatureUnit, hasUnit), culture, "TextBrush", FontWeight.SemiBold)),
        ];
    }

    private static ImmutableSolidColorBrush CreateBrush(ChartFrame frame, ChartSlot slot, Quantity quantity) => new(ToColor(frame.GetColor(slot, quantity)));

    private static Color ToColor(SKColor color) => new(color.Alpha, color.Red, color.Green, color.Blue);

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
