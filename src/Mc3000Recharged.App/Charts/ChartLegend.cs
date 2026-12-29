using Avalonia;
using Avalonia.Media;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Shows the values of stacked fields: those of all slots next to the field of a quantity, and those of all quantities above the field of
/// a slot. There is nothing to see if all curves share one field.
/// </summary>
internal sealed class ChartLegend : ChartOverlay
{
    #region Constants

    private const double FontSize = 12;
    private const double RowHeight = 15.5;

    /// <summary>Between the curves and the values.</summary>
    private const double Distance = 18;

    private const double SampleWidth = 20;
    private const double SmallSampleWidth = 8;
    private const double DotRadius = 4;
    private const double Gap = 6;

    /// <summary>Between the values above a field.</summary>
    private const double ValueGap = 16;

    /// <summary>The number of values in each row if there is not enough room for the names of the slots.</summary>
    private const int CompactColumnCount = 2;

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        if (Chart is not { Frame: { IsStacked: true, IsDrawable: true } frame, Values: var slots })
        {
            return;
        }

        if (frame.Layout == ChartLayout.BySlot)
        {
            foreach (var slot in slots)
            {
                DrawHeader(context, frame, slot);
            }

            return;
        }

        for (var row = 0; row < frame.Ranges.Count; row++)
        {
            var quantity = QuantityExtensions.Each.Where(frame.Ranges.ContainsKey).ElementAt(row);

            // The title is at the same height as the highest label of the axis, so the rows can also use the space below the field.
            var field = frame.Fields[row];
            var left = field.Right + Distance;
            var area = new Rect(
                left, field.Top - (RowHeight / 2), Math.Max(0, frame.Size.Width - left), field.Height + ChartGeometry.QuantityDistance);
            var title = CreateText(
                $"{frame.Texts.Names[quantity]}, {quantity.GetUnit(frame.TemperatureUnit)}", frame, "TextBrush", FontWeight.SemiBold);
            DrawText(context, title, area.Left, area.Top);
            var rows = area.WithY(area.Top + RowHeight).WithHeight(area.Height - RowHeight);

            if (slots.Count * RowHeight <= rows.Height)
            {
                DrawRows(context, frame, quantity, slots, rows);
            }
            else
            {
                DrawCompactRows(context, frame, quantity, slots, rows);
            }
        }
    }

    #endregion

    #region Private Methods

    /// <summary>
    /// Draws the name of a slot and its values above its field. All lines are solid here, so they can be short if there is not enough room.
    /// </summary>
    private void DrawHeader(DrawingContext context, ChartFrame frame, SlotReadout slot)
    {
        var name = CreateText(frame.Texts.SlotNames[slot.Slot.Index], frame, "TextBrush", FontWeight.SemiBold);
        var values = slot.Values
            .Select(value => (
                value.Quantity,
                Text: CreateText(
                    value.Quantity.FormatRange(value.Value, frame.Texts.Culture, frame.TemperatureUnit, hasUnit: true), frame, "TextBrush", FontWeight.Normal)))
            .ToArray();
        var field = frame.GetField(slot.Slot, Quantity.Voltage);
        var top = field.Top - ((ChartGeometry.SlotDistance + RowHeight) / 2);
        var middle = top + (RowHeight / 2);
        var color = frame.Colors.Slots[slot.Slot.Index];
        context.DrawEllipse(CreateBrush(color), null, new Point(field.Left + DotRadius, middle), DotRadius, DotRadius);
        var left = field.Left + (2 * DotRadius) + Gap;
        DrawText(context, name, left, top);
        left += name.Width + ValueGap;
        var width = left - field.Left + values.Sum(value => SampleWidth + Gap + value.Text.Width + ValueGap) - ValueGap;
        var sampleWidth = width <= field.Width ? SampleWidth : SmallSampleWidth;

        foreach (var (quantity, text) in values)
        {
            context.DrawLine(CreatePen(frame, slot.Slot, quantity), new Point(left, middle), new Point(left + sampleWidth, middle));
            left += sampleWidth + Gap;
            DrawText(context, text, left, top);
            left += text.Width + ValueGap;
        }
    }

    /// <summary>Draws a short piece of the line of a curve.</summary>
    private static void DrawSample(DrawingContext context, ChartFrame frame, ChartSlot slot, Quantity quantity, Point start)
    {
        context.DrawLine(CreatePen(frame, slot, quantity), start, start + new Vector(SampleWidth, 0));
    }

    /// <summary>Draws a row for each slot.</summary>
    private void DrawRows(DrawingContext context, ChartFrame frame, Quantity quantity, IReadOnlyList<SlotReadout> slots, Rect area)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            var top = area.Top + (index * RowHeight);
            var name = CreateText(frame.Texts.SlotNames[slots[index].Slot.Index], frame, "MutedTextBrush", FontWeight.Normal);
            DrawText(context, name, area.Left + SampleWidth + Gap, top);
            DrawValue(context, frame, quantity, slots[index], new Rect(area.Left, top, area.Width, RowHeight));
            DrawSample(context, frame, slots[index].Slot, quantity, new Point(area.Left, top + (RowHeight / 2)));
        }
    }

    /// <summary>Draws the values of several slots next to each other. Only their colors show which slots they belong to.</summary>
    private void DrawCompactRows(DrawingContext context, ChartFrame frame, Quantity quantity, IReadOnlyList<SlotReadout> slots, Rect area)
    {
        const double columnGap = 10;
        var width = Math.Max(0, (area.Width - columnGap) / CompactColumnCount);

        for (var index = 0; index < slots.Count; index++)
        {
            var (row, column) = Math.DivRem(index, CompactColumnCount);
            var cell = new Rect(area.Left + (column * (width + columnGap)), area.Top + (row * RowHeight), width, RowHeight);
            var sample = new Pen(CreateBrush(frame, slots[index].Slot, quantity), SampleLineWidth);
            context.DrawLine(sample, new Point(cell.Left, cell.Center.Y), new Point(cell.Left + SmallSampleWidth, cell.Center.Y));
            DrawValue(context, frame, quantity, slots[index], cell);
        }
    }

    /// <summary>Draws the value of a slot at the right side of a cell.</summary>
    private void DrawValue(DrawingContext context, ChartFrame frame, Quantity quantity, SlotReadout slot, Rect cell)
    {
        var value = slot.Values.First(value => value.Quantity == quantity).Value;
        var text = quantity.FormatRange(value, frame.Texts.Culture, frame.TemperatureUnit, hasUnit: false);
        var formatted = CreateText(text, frame, "TextBrush", FontWeight.SemiBold);
        DrawText(context, formatted, cell.Right - formatted.Width, cell.Top);
    }

    private static void DrawText(DrawingContext context, FormattedText text, double left, double top)
    {
        context.DrawText(text, new Point(left, top + ((RowHeight - text.Height) / 2)));
    }

    private FormattedText CreateText(string text, ChartFrame frame, string brush, FontWeight weight)
    {
        return CreateText(text, frame.Texts.Culture, brush, weight, FontSize);
    }

    #endregion
}
