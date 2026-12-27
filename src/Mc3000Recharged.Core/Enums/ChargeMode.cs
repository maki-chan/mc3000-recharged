namespace Mc3000Recharged.Core.Enums;

/// <summary>
/// The mode codes of most battery types. NiZn and RAM have no storage or break-in mode. According to firmware 1.27,
/// they use 2 for discharging and 3 for cycles instead.
/// </summary>
public enum ChargeMode : byte
{
    Charge = 0,
    Refresh = 1,

    /// <summary>Storage for lithium types, break-in for all other types.</summary>
    StorageOrBreakIn = 2,
    Discharge = 3,
    Cycle = 4,
}
