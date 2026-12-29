using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>A large chart with the buttons above it.</summary>
internal sealed partial class ChartView : UserControl
{
    #region Fields

    public static readonly StyledProperty<object?> ActionProperty = AvaloniaProperty.Register<ChartView, object?>(nameof(Action));

    #endregion

    #region Properties

    /// <summary>An additional button at the right side.</summary>
    public object? Action
    {
        get => GetValue(ActionProperty);
        set => SetValue(ActionProperty, value);
    }

    #endregion

    #region Constructors

    public ChartView() => InitializeComponent();

    #endregion

    #region Private Methods

    /// <summary>The chart highlights the curves of this quantity.</summary>
    private void OnQuantityEntered(object? sender, PointerEventArgs e) => Highlight((sender as Control)?.Tag as Quantity?);

    private void OnQuantityExited(object? sender, PointerEventArgs e) => Highlight(null);

    private void Highlight(Quantity? quantity)
    {
        if (DataContext is ChartViewModel { Chart: var chart })
        {
            chart.Highlight = quantity is null ? null : new ChartHighlight(null, quantity);
        }
    }

    /// <summary>Like in a menu, a click is enough. With the arrow keys, the list stays open.</summary>
    private void OnTimeRangeClick(object? sender, RoutedEventArgs e) => TimeRangeButton.Flyout?.Hide();

    #endregion
}
