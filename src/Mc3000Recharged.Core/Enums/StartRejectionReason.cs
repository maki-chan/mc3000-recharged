namespace Mc3000Recharged.Core.Enums;

/// <summary>Why the slots were not started.</summary>
public enum StartRejectionReason
{
    /// <summary>A slot reports an error. The charger would only clear it and start nothing.</summary>
    SlotError,

    /// <summary>All slots are empty.</summary>
    NoBattery,

    /// <summary>Every slot with a battery is already running. The charger would ignore the command.</summary>
    AlreadyRunning,

    /// <summary>A slot has settings that are not allowed or cannot be checked.</summary>
    SettingsNotAllowed,

    /// <summary>A slot has other settings than the caller expects.</summary>
    SettingsChanged,
}
