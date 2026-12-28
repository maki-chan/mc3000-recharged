using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>Voltage and current limits of one battery type. Voltages are in mV, currents in mA.</summary>
public sealed record BatteryLimits(
    ValueRange ChargeCutoff,
    ValueRange DischargeCutoff,
    ValueRange? Storage,
    ValueRange Restart,
    int MaximumChargeCurrentMa)
{
    #region Constants

    public const int MaximumCapacityMah = 10000;
    public const int MinimumCurrentMa = 50;
    public const int MaximumDischargeCurrentMa = 1000;
    public const int MinimumCycles = 1;
    public const int MaximumCycles = 99;
    public const int MaximumRestMinutes = 240;
    public const int MinimumDeltaPeakMv = 3;
    public const int MaximumDeltaPeakMv = 20;
    public const int MaximumTrickleCurrentMa = 300;
    public const int TrickleCurrentStepMa = 10;
    public const int MaximumCutTimeMinutes = 1440;

    #endregion

    #region Fields

    /// <summary>
    /// The menu of firmware 1.27 allows 20 to 70 °C, or 68 to 158 °F. Below that, which it shows as OFF, the charger does not check the
    /// temperature of the battery at all.
    /// </summary>
    private static readonly ValueRange CutTemperatureC = new(20, 45, 70);

    /// <summary>The same limits as <see cref="CutTemperatureC"/>.</summary>
    private static readonly ValueRange CutTemperatureF = new(68, 113, 158);

    private static readonly BatteryLimits Nickel = new(
        new(1470, 1650, 1800), new(100, 900, 1100), null, new(1300, 1350, 1450), 2000);

    private static readonly Dictionary<BatteryType, BatteryLimits> All = new()
    {
        [BatteryType.LiIon] = new(new(4000, 4200, 4250), new(2500, 3000, 3650), new(3650, 3800, 4000), new(3980, 4150, 4180), 3000),
        [BatteryType.LiFe] = new(new(3400, 3600, 3650), new(2000, 2900, 3150), new(3150, 3300, 3400), new(3380, 3550, 3580), 3000),
        [BatteryType.LiHv] = new(new(4100, 4350, 4400), new(2650, 3300, 3750), new(3750, 3900, 4100), new(4080, 4250, 4330), 3000),
        [BatteryType.NiMh] = Nickel,
        [BatteryType.NiCd] = Nickel,
        [BatteryType.NiZn] = new(new(1850, 1900, 1950), new(1000, 1200, 1300), null, new(1500, 1600, 1880), 2000),
        [BatteryType.Eneloop] = new(new(1480, 1650, 1800), new(500, 900, 1000), null, new(1300, 1350, 1450), 2000),
        [BatteryType.Ram] = new(new(1400, 1650, 1700), new(700, 800, 1300), null, new(1400, 1450, 1500), 2000),
        [BatteryType.Lto] = new(new(2600, 2850, 2900), new(1500, 1800, 2250), new(2250, 2400, 2600), new(2580, 2700, 2830), 3000),
    };

    #endregion

    #region Public Methods

    /// <exception cref="ArgumentOutOfRangeException">The battery type is unknown.</exception>
    public static BatteryLimits For(BatteryType type)
    {
        return All.TryGetValue(type, out var limits)
            ? limits
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown battery type.");
    }

    /// <summary>The range for the cut temperature, which is the same for all battery types.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The unit is unknown.</exception>
    public static ValueRange CutTemperatureFor(TemperatureUnit unit)
    {
        return unit switch
        {
            TemperatureUnit.Celsius => CutTemperatureC,
            TemperatureUnit.Fahrenheit => CutTemperatureF,
            _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown temperature unit."),
        };
    }

    /// <summary>The range for the charge cutoff field, which holds the storage voltage in storage mode.</summary>
    public ValueRange ChargeCutoffFor(ChargeMode mode)
    {
        return mode == ChargeMode.StorageOrBreakIn && Storage is { } storage ? storage : ChargeCutoff;
    }

    #endregion
}
