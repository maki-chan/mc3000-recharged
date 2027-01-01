using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Recordings;

/// <summary>One part of a program, for example a discharge or the rest after it.</summary>
/// <param name="Status">What the slot was doing.</param>
/// <param name="Cycle">The number of the cycle, as the charger has reported it.</param>
/// <param name="StartMs">The time since the start of the recording.</param>
/// <param name="CapacityMah">The capacity that the charger has reported last in this step.</param>
/// <param name="EnergyMwh">The energy that the charger has reported last in this step.</param>
internal sealed record RecordedStep(SlotStatus Status, int Cycle, long StartMs, decimal CapacityMah, int EnergyMwh);
