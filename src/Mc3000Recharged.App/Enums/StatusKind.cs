namespace Mc3000Recharged.App.Enums;

/// <summary>Decides on the color and the icon of a slot status.</summary>
internal enum StatusKind
{
    /// <summary>Nothing is known about the slot, or its status is unknown.</summary>
    Idle,

    /// <summary>No program is running.</summary>
    Standby,
    Resting,
    Charging,
    Discharging,
    Finished,
    Error,
}
