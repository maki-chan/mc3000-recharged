using Avalonia.Interactivity;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>Tells which slot the user has selected or removed from the selection.</summary>
internal sealed class SlotToggledEventArgs(RoutedEvent routedEvent, SlotViewModel slot, bool isCurve) : RoutedEventArgs(routedEvent)
{
    #region Properties

    internal SlotViewModel Slot { get; } = slot;

    /// <summary>True if the user has clicked the small curve of the card.</summary>
    internal bool IsCurve { get; } = isCurve;

    #endregion
}
