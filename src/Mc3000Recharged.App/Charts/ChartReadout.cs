using Avalonia;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>The values of all visible curves below the mouse.</summary>
/// <param name="Pointer">The position of the mouse within the chart.</param>
/// <param name="Time">The time since the first reading as text.</param>
/// <param name="Values">The reading of each visible quantity, or the block that contains it. Empty if it is missing.</param>
/// <param name="BlockDuration">The time of a block as text if the readings there were thinned out, or null.</param>
internal sealed record ChartReadout(
    Point Pointer, string Time, IReadOnlyList<(Quantity Quantity, ValueBlock Value)> Values, string? BlockDuration);
