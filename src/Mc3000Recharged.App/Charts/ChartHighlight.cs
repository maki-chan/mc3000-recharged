using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>The curves that stand out, while all others are pale.</summary>
/// <param name="Slot">The index of their slot, or null for all slots.</param>
/// <param name="Quantity">Their quantity, or null for all quantities.</param>
internal readonly record struct ChartHighlight(int? Slot, Quantity? Quantity)
{
    #region Internal Methods

    internal bool Contains(int slot, Quantity quantity) => (Slot ?? slot) == slot && (Quantity ?? quantity) == quantity;

    #endregion
}
