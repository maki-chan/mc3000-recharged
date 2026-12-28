using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>One measurement of one slot as reported by the charger.</summary>
public sealed record LiveData
{
    #region Properties

    /// <summary>Zero-based slot index.</summary>
    public int Slot { get; internal init; }

    public BatteryType BatteryType { get; internal init; }

    public ChargeMode Mode { get; internal init; }

    public int Cycle { get; internal init; }

    public SlotStatus Status { get; internal init; }

    /// <summary>
    /// Program time. The charger sends 16 bits, so the value cannot exceed 65535 s (about 18.2 hours).
    /// Use the timestamp of the reading for long recordings.
    /// </summary>
    public TimeSpan Elapsed { get; internal init; }

    public int VoltageMv { get; internal init; }

    public int CurrentMa { get; internal init; }

    public decimal CapacityMah { get; internal init; }

    /// <summary>
    /// The unit that the charger is set to. The temperatures here are always in °C. Use
    /// <see cref="TemperatureUnitExtensions.FromCelsius"/> to show them like the charger does.
    /// </summary>
    public TemperatureUnit TemperatureUnit { get; internal init; }

    public decimal BatteryTemperatureC { get; internal init; }

    /// <summary>Null if there is no measurement, for example because the slot is empty or a program has only just started.</summary>
    public int? InternalResistanceMilliohm { get; internal init; }

    /// <summary>Internal temperature, which the display calls SysTemp.</summary>
    public decimal ChargerTemperatureC { get; internal init; }

    public int EnergyMwh { get; internal init; }

    /// <summary>A little more than <see cref="CurrentMa"/> times <see cref="VoltageMv"/> while charging.</summary>
    public int PowerMw { get; internal init; }

    /// <summary>
    /// True if the LED of the slot is red or green. In standby, it alternates between both, and it is off if the slot is empty. The
    /// charger has no other sign for a missing battery and may still report the old voltage.
    /// </summary>
    public bool IsLedOn { get; internal init; }

    /// <summary>
    /// True if there is no battery in the slot. The LEDs only show this in standby, so a slot with any other status never counts as
    /// empty.
    /// </summary>
    public bool IsSlotEmpty => Status == SlotStatus.Standby && !IsLedOn;

    #endregion
}
