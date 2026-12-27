using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>The program of one slot, limited to the values that can be written.</summary>
public sealed record SlotSettings
{
    #region Constants

    /// <summary>Restart voltage of a slot that does not charge again after it has finished.</summary>
    public const int RestartOff = 0;

    /// <summary>Capacity of a slot without a capacity limit.</summary>
    public const int CapacityUnlimited = 0;

    #endregion

    #region Properties

    public BatteryType BatteryType { get; init; }

    public ChargeMode Mode { get; init; }

    /// <summary>Charging stops at this capacity, unless it is <see cref="CapacityUnlimited"/>.</summary>
    public int CapacityMah { get; init; }

    public int ChargeCurrentMa { get; init; }

    public int DischargeCurrentMa { get; init; }

    public int DischargeCutoffMv { get; init; }

    /// <summary>End voltage for charging. In storage mode this is the storage voltage.</summary>
    public int ChargeCutoffMv { get; init; }

    public int ChargeEndCurrentMa { get; init; }

    public int DischargeEndCurrentMa { get; init; }

    public int Cycles { get; init; }

    public int ChargeRestMinutes { get; init; }

    public int DischargeRestMinutes { get; init; }

    public CycleMode CycleMode { get; init; }

    public int DeltaPeakMv { get; init; }

    /// <summary>Trickle current. The charger stores it in steps of 10 mA.</summary>
    public int TrickleCurrentMa { get; init; }

    /// <summary>
    /// When the trickle current is applied. An unknown value from the charger is kept as it is, see
    /// <see cref="TrickleTimeExtensions"/>, but cannot be written back.
    /// </summary>
    public TrickleTime TrickleTime { get; init; }

    public int CutTemperatureC { get; init; }

    public int CutTimeMinutes { get; init; }

    /// <summary>
    /// Charging starts again below this voltage, unless it is <see cref="RestartOff"/>, which is the default of the
    /// charger.
    /// </summary>
    public int RestartVoltageMv { get; init; }

    #endregion
}
