namespace Mc3000Recharged.App.Charts;

/// <summary>A slot whose curves are in the chart.</summary>
/// <param name="Index">Its zero-based index, which decides about its name and its color.</param>
/// <param name="History">Its readings.</param>
internal sealed record ChartSlot(int Index, SlotHistory History);
