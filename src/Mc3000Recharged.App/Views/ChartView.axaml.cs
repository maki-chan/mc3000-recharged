using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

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

    /// <summary>Like in a menu, a click is enough. With the arrow keys, the list stays open.</summary>
    private void OnTimeRangeClick(object? sender, RoutedEventArgs e) => TimeRangeButton.Flyout?.Hide();

    #endregion
}
