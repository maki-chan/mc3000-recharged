using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Mc3000Recharged.App.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Shows something in front of the chart that depends on the position of the mouse, so that the curves do not have to be drawn again.
/// </summary>
internal abstract class ChartOverlay : Control
{
    #region Constants

    /// <summary>The thickness of the lines that show the color of a curve.</summary>
    protected const double SampleLineWidth = 2;

    #endregion

    #region Fields

    public static readonly StyledProperty<ChartSurface?> ChartProperty = AvaloniaProperty.Register<ChartOverlay, ChartSurface?>(nameof(Chart));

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

    protected ChartOverlay()
    {
        IsHitTestVisible = false;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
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

    /// <summary>Returns the brush for a curve.</summary>
    protected static ImmutableSolidColorBrush CreateBrush(ChartFrame frame, ChartSlot slot, Quantity quantity)
    {
        return CreateBrush(frame.GetColor(slot, quantity));
    }

    protected static ImmutableSolidColorBrush CreateBrush(SKColor color) => new(new Color(color.Alpha, color.Red, color.Green, color.Blue));

    /// <summary>Returns the pen for a short piece of a curve.</summary>
    protected static Pen CreatePen(ChartFrame frame, ChartSlot slot, Quantity quantity)
    {
        return LineSample.CreatePen(CreateBrush(frame, slot, quantity), SampleLineWidth, frame.GetDashes(quantity));
    }

    protected FormattedText CreateText(string text, CultureInfo culture, string brush, FontWeight weight, double fontSize)
    {
        var typeface = new Typeface(GetValue(TextBlock.FontFamilyProperty), weight: weight);

        return new FormattedText(text, culture, FlowDirection.LeftToRight, typeface, fontSize, FindBrush(brush));
    }

    protected IBrush? FindBrush(string key) => this.TryFindResource(key, ActualThemeVariant, out var resource) ? resource as IBrush : null;

    #endregion

    #region Private Methods

    private void OnReadoutChanged(object? sender, EventArgs e) => InvalidateVisual();

    #endregion
}
