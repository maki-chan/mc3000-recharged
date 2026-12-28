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

    public decimal BatteryTemperatureC { get; internal init; }

    /// <summary>Null if there is no measurement, for example because the slot is empty or a program has only just started.</summary>
    public int? InternalResistanceMilliohm { get; internal init; }

    /// <summary>Internal temperature, which the display calls SysTemp.</summary>
    public decimal ChargerTemperatureC { get; internal init; }

    public int EnergyMwh { get; internal init; }

    /// <summary>A little more than <see cref="CurrentMa"/> times <see cref="VoltageMv"/> while charging.</summary>
    public int PowerMw { get; internal init; }

    #endregion
}
