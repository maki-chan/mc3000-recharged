using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Presets;

/// <summary>The settings that a new preset begins with.</summary>
internal static class PresetDefaults
{
    #region Constants

    private const int CurrentMa = 500;
    private const int EndCurrentMa = 100;
    private const int RestMinutes = 10;
    private const int TimeLimitMinutes = 360;

    #endregion

    #region Internal Methods

    /// <summary>
    /// Returns a program for NiMH batteries with a low current. If somebody forgets to choose the battery type, its end voltage is far
    /// below the voltage of a lithium battery, so it cannot overcharge one.
    /// </summary>
    internal static SlotSettings Create(TemperatureUnit unit)
    {
        var limits = BatteryLimits.For(BatteryType.NiMh);

        return new SlotSettings
        {
            BatteryType = BatteryType.NiMh,
            Mode = ChargeMode.Charge,
            CapacityMah = SlotSettings.CapacityUnlimited,
            ChargeCurrentMa = CurrentMa,
            ChargeCutoffMv = limits.ChargeCutoff.Default,
            ChargeEndCurrentMa = EndCurrentMa,
            DischargeCurrentMa = CurrentMa,
            DischargeCutoffMv = limits.DischargeCutoff.Default,
            DischargeEndCurrentMa = EndCurrentMa,
            CycleMode = CycleMode.ChargeDischarge,
            Cycles = BatteryLimits.MinimumCycles,
            ChargeRestMinutes = RestMinutes,
            DischargeRestMinutes = RestMinutes,
            DeltaPeakMv = BatteryLimits.MinimumDeltaPeakMv,
            TrickleTime = TrickleTime.Off,
            RestartVoltageMv = SlotSettings.RestartOff,
            CutTemperature = BatteryLimits.CutTemperatureFor(unit).Default,
            TemperatureUnit = unit,
            CutTimeMinutes = TimeLimitMinutes,
        };
    }

    #endregion
}
