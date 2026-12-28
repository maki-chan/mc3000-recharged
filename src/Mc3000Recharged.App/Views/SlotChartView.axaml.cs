using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Mc3000Recharged.App.Views;

/// <summary>Shows all curves of one slot in a large chart.</summary>
internal sealed partial class SlotChartView : UserControl
{
    #region Constructors

    public SlotChartView() => InitializeComponent();

    #endregion

    #region Private Methods

    /// <summary>Like in a menu, a click is enough. With the arrow keys, the list stays open.</summary>
    private void OnTimeRangeClick(object? sender, RoutedEventArgs e) => TimeRangeButton.Flyout?.Hide();

    #endregion
}
