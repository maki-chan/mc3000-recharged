using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>The values of one slot below the mouse.</summary>
/// <param name="Slot">The slot.</param>
/// <param name="Values">The reading of each visible quantity, or the block that contains it. Empty if it is missing.</param>
internal sealed record SlotReadout(ChartSlot Slot, IReadOnlyList<(Quantity Quantity, ValueBlock Value)> Values);
