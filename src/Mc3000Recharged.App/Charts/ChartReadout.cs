using Avalonia;

namespace Mc3000Recharged.App.Charts;

/// <summary>The values of all visible curves below the mouse.</summary>
/// <param name="Pointer">The position of the mouse within the chart.</param>
/// <param name="Time">The time since the first reading as text.</param>
/// <param name="Slots">The values of each slot that has any.</param>
/// <param name="BlockDuration">The time of a block as text if the readings there were thinned out, or null.</param>
internal sealed record ChartReadout(Point Pointer, string Time, IReadOnlyList<SlotReadout> Slots, string? BlockDuration);
