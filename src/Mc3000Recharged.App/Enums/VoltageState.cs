namespace Mc3000Recharged.App.Enums;

/// <summary>What the voltage that the charger reports for a slot is worth.</summary>
internal enum VoltageState
{
    /// <summary>The voltage is current.</summary>
    Live,

    /// <summary>The voltage is probably still the one from the end of the last program.</summary>
    LastMeasured,

    /// <summary>The battery was taken out and may have been replaced, so the voltage may belong to another one.</summary>
    Unknown,

    /// <summary>The slot is empty.</summary>
    NoBattery,
}
