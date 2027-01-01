namespace Mc3000Recharged.App.Recordings;

/// <summary>One reading of a recording, exactly as the charger has sent it. All temperatures are in °C.</summary>
internal readonly record struct RecordedReading
{
    #region Properties

    /// <summary>The time since the start of the recording. Never lower than the one of the reading before.</summary>
    internal long TimeMs { get; init; }

    /// <summary>The index of the step to which the reading belongs.</summary>
    internal int Step { get; init; }

    /// <summary>True if the app could not read the slot for a while before this reading.</summary>
    internal bool IsAfterGap { get; init; }

    internal int ElapsedSeconds { get; init; }

    internal int VoltageMv { get; init; }

    /// <summary>Without a sign, also while discharging.</summary>
    internal int CurrentMa { get; init; }

    internal decimal CapacityMah { get; init; }

    internal int EnergyMwh { get; init; }

    internal int PowerMw { get; init; }

    internal decimal BatteryTemperatureC { get; init; }

    internal decimal ChargerTemperatureC { get; init; }

    /// <summary>Null if there was no measurement.</summary>
    internal int? ResistanceMilliohm { get; init; }

    #endregion
}
