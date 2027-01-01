using Avalonia;

namespace Mc3000Recharged.App.Charts;

/// <summary>The values of all visible curves below the mouse.</summary>
/// <param name="Pointer">The position of the mouse within the chart.</param>
/// <param name="Time">The time since the first reading as text.</param>
/// <param name="Slots">The values of each slot that has any.</param>
/// <param name="BlockDuration">The time of a block as text if the readings there were thinned out, or null.</param>
internal sealed record ChartReadout(Point Pointer, string Time, IReadOnlyList<SlotReadout> Slots, string? BlockDuration)
{
    #region Properties

    /// <summary>The date and the time of day as text. Null if the chart does not show them.</summary>
    internal string? TimeOfDay { get; init; }

    /// <summary>Everything about the time. Together, it is clear in the repeated hour in autumn too.</summary>
    internal string TimeText => TimeOfDay is null ? $"{Time} h" : $"{TimeOfDay} · {Time} h";

    #endregion
}
