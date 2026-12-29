using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>How far the curves of a slot are drawn at one moment.</summary>
/// <param name="Slot">The slot.</param>
/// <param name="Head">The time up to which its curves are drawn, in seconds.</param>
/// <param name="Count">The number of rows of its history to draw.</param>
/// <param name="PreviousCount">The number of rows that were drawn before the latest reading.</param>
/// <param name="Blend">From 0, where the curves have the same heights as before the latest reading, to 1.</param>
/// <param name="LatestValues">The value of each visible quantity at the end of the curves, which is NaN if it is missing.</param>
internal sealed record ChartSlotState(
    ChartSlot Slot, double Head, int Count, int PreviousCount, double Blend, IReadOnlyDictionary<Quantity, float> LatestValues);
