namespace Mc3000Recharged.App.Enums;

/// <summary>What a slot does, which depends on its mode code and on its battery type.</summary>
internal enum SlotProgram
{
    Unknown,
    Charge,
    Refresh,
    Storage,
    BreakIn,
    Discharge,
    Cycle,
}
