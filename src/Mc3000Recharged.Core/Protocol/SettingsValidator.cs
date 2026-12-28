using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>Checks settings against the limits of the charger before they are written.</summary>
public static class SettingsValidator
{
    #region Public Methods

    /// <summary>
    /// NiZn and RAM are never written for now: they use other mode codes than the other types, see
    /// <see cref="ChargeMode"/>, and this has not been checked with a real charger.
    /// </summary>
    public static bool IsWritable(BatteryType type) => Enum.IsDefined(type) && type is not (BatteryType.NiZn or BatteryType.Ram);

    /// <returns>All violations, or an empty list if the settings may be written.</returns>
    public static IReadOnlyList<string> Validate(SlotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var errors = ValidateCodes(
            (byte)settings.BatteryType,
            (byte)settings.Mode,
            (byte)settings.CycleMode,
            (byte)settings.TrickleTime,
            (byte)settings.TemperatureUnit);

        // Without a supported battery type there are no limits to compare the other values with.
        if (!IsWritable(settings.BatteryType))
        {
            return errors;
        }

        var limits = BatteryLimits.For(settings.BatteryType);
        var chargeCutoff = limits.ChargeCutoffFor(settings.Mode);

        Check("Capacity", settings.CapacityMah, 0, BatteryLimits.MaximumCapacityMah, "mAh");
        Check("Charge current", settings.ChargeCurrentMa, BatteryLimits.MinimumCurrentMa, limits.MaximumChargeCurrentMa, "mA");
        Check(
            "Discharge current",
            settings.DischargeCurrentMa,
            BatteryLimits.MinimumCurrentMa,
            BatteryLimits.MaximumDischargeCurrentMa,
            "mA");
        Check("Discharge cutoff", settings.DischargeCutoffMv, limits.DischargeCutoff.Minimum, limits.DischargeCutoff.Maximum, "mV");
        Check("Charge cutoff", settings.ChargeCutoffMv, chargeCutoff.Minimum, chargeCutoff.Maximum, "mV");

        if (settings.RestartVoltageMv != SlotSettings.RestartOff)
        {
            Check("Restart voltage", settings.RestartVoltageMv, limits.Restart.Minimum, limits.Restart.Maximum, "mV");
        }

        // No documented limits exist for the end currents. More than the current itself makes no sense.
        Check("Charge end current", settings.ChargeEndCurrentMa, 0, Math.Max(0, settings.ChargeCurrentMa), "mA");
        Check("Discharge end current", settings.DischargeEndCurrentMa, 0, Math.Max(0, settings.DischargeCurrentMa), "mA");

        Check("Cycles", settings.Cycles, BatteryLimits.MinimumCycles, BatteryLimits.MaximumCycles, "");
        Check("Rest after charging", settings.ChargeRestMinutes, 0, BatteryLimits.MaximumRestMinutes, "min");
        Check("Rest after discharging", settings.DischargeRestMinutes, 0, BatteryLimits.MaximumRestMinutes, "min");
        Check("Delta peak", settings.DeltaPeakMv, BatteryLimits.MinimumDeltaPeakMv, BatteryLimits.MaximumDeltaPeakMv, "mV");
        Check("Trickle current", settings.TrickleCurrentMa, 0, BatteryLimits.MaximumTrickleCurrentMa, "mA");

        // An unknown unit is an error already, and there are no limits for it.
        if (Enum.IsDefined(settings.TemperatureUnit))
        {
            var cutTemperature = BatteryLimits.CutTemperatureFor(settings.TemperatureUnit);
            Check(
                "Cut temperature",
                settings.CutTemperature,
                cutTemperature.Minimum,
                cutTemperature.Maximum,
                settings.TemperatureUnit.Symbol);
        }

        Check("Cut time", settings.CutTimeMinutes, 0, BatteryLimits.MaximumCutTimeMinutes, "min");

        if (settings.TrickleCurrentMa % BatteryLimits.TrickleCurrentStepMa != 0)
        {
            errors.Add($"Trickle current must be a multiple of {BatteryLimits.TrickleCurrentStepMa} mA.");
        }

        return errors;

        void Check(string name, int value, int minimum, int maximum, string unit)
        {
            if (value < minimum || value > maximum)
            {
                errors.Add($"{name} {value} {unit}".TrimEnd() + $" is outside {minimum}-{maximum} {unit}".TrimEnd() + ".");
            }
        }
    }

    #endregion

    #region Internal Methods

    /// <exception cref="SettingsRejectedException">At least one value is not allowed.</exception>
    internal static void EnsureValid(SlotSettings settings)
    {
        var errors = Validate(settings);

        if (errors.Count > 0)
        {
            throw new SettingsRejectedException(errors);
        }
    }

    /// <summary>Checks the values that stand for a fixed list of options, in the form in which they are sent.</summary>
    internal static List<string> ValidateCodes(byte batteryType, byte mode, byte cycleMode, byte trickleTime, byte temperatureUnit)
    {
        var errors = new List<string>();
        CheckKnown<BatteryType>("Battery type", batteryType);

        if (Enum.IsDefined(typeof(BatteryType), batteryType) && !IsWritable((BatteryType)batteryType))
        {
            errors.Add($"Writing settings for {(BatteryType)batteryType} is not supported yet.");
        }

        CheckKnown<ChargeMode>("Mode", mode);
        CheckKnown<CycleMode>("Cycle mode", cycleMode);
        CheckKnown<TrickleTime>("Trickle time", trickleTime);
        CheckKnown<TemperatureUnit>("Temperature unit", temperatureUnit);

        return errors;

        void CheckKnown<TEnum>(string name, byte value)
            where TEnum : struct, Enum
        {
            if (!Enum.IsDefined(typeof(TEnum), value))
            {
                errors.Add($"{name} {value} is unknown.");
            }
        }
    }

    #endregion
}
