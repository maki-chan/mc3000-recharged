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

    /// <summary>
    /// The charger stops a slot if its battery gets warmer. In whole degrees of the <see cref="TemperatureUnit"/>, exactly as the
    /// charger stores it.
    /// </summary>
    public int CutTemperature { get; init; }

    /// <summary>
    /// The unit that the charger is set to. It belongs to the charger, so it cannot be changed by writing. As a part of the settings,
    /// it makes sure that 45 °C and 45 °F never count as the same.
    /// </summary>
    public TemperatureUnit TemperatureUnit { get; init; }

    public int CutTimeMinutes { get; init; }

    /// <summary>
    /// Charging starts again below this voltage, unless it is <see cref="RestartOff"/>, which is the default of the
    /// charger.
    /// </summary>
    public int RestartVoltageMv { get; init; }

    #endregion

    #region Public Methods

    /// <summary>
    /// Returns the same settings for a charger that is set to this unit. A cut temperature between two whole degrees is rounded down,
    /// so that the charger never stops a slot later than intended.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The old or the new unit is unknown.</exception>
    public SlotSettings ConvertTo(TemperatureUnit unit)
    {
        if (!Enum.IsDefined(unit) || !Enum.IsDefined(TemperatureUnit))
        {
            throw new ArgumentOutOfRangeException(nameof(unit), $"Cannot convert from unit {TemperatureUnit} to unit {unit}.");
        }

        if (unit == TemperatureUnit)
        {
            return this;
        }

        var celsius = TemperatureUnit.ToCelsius(CutTemperature);

        return this with { CutTemperature = (int)decimal.Floor(unit.FromCelsius(celsius)), TemperatureUnit = unit };
    }

    #endregion
}
