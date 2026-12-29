using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

internal sealed partial class MonitorView : UserControl
{
    #region Fields

    /// <summary>The card that the last click has selected or removed from the selection. Null if it was somewhere else.</summary>
    private SlotToggledEventArgs? _lastToggle;

    #endregion

    #region Constructors

    public MonitorView()
    {
        InitializeComponent();
        AddHandler(SlotCard.ToggledEvent, (_, e) => _lastToggle = e);
        AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel);
    }

    #endregion

    #region Private Methods

    /// <summary>
    /// The first click of a double-click opens or closes the sidebar, which moves the cards. So the second one may hit something else,
    /// although the mouse has not moved. It still belongs to the first card, where it undoes the first click.
    /// </summary>
    private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var toggle = _lastToggle;
        _lastToggle = null;

        // The count only goes on for quick clicks at the same position of the window.
        if (toggle is null || e.ClickCount == 1 || DataContext is not MonitorViewModel monitor)
        {
            return;
        }

        e.Handled = true;
        monitor.UndoClick(toggle.Slot);

        if (toggle.IsCurve)
        {
            toggle.Slot.OpenChartCommand.Execute(null);
        }
    }

    #endregion
}
