using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Extensions;

/// <summary>Makes it possible to handle all settings of a slot in the same way.</summary>
internal static class SlotSettingsExtensions
{
    extension(SlotSettings settings)
    {
        #region Properties

        internal SlotProgram Program => settings.BatteryType.GetProgram(settings.Mode);

        #endregion

        #region Internal Methods

        internal int Get(SlotSetting setting)
        {
            return setting switch
            {
                SlotSetting.BatteryType => (int)settings.BatteryType,
                SlotSetting.Mode => (int)settings.Mode,
                SlotSetting.CapacityLimit => settings.CapacityMah,
                SlotSetting.ChargeCurrent => settings.ChargeCurrentMa,
                SlotSetting.ChargeEndVoltage => settings.ChargeCutoffMv,
                SlotSetting.ChargeEndCurrent => settings.ChargeEndCurrentMa,
                SlotSetting.DischargeCurrent => settings.DischargeCurrentMa,
                SlotSetting.DischargeEndVoltage => settings.DischargeCutoffMv,
                SlotSetting.DischargeEndCurrent => settings.DischargeEndCurrentMa,
                SlotSetting.CycleMode => (int)settings.CycleMode,
                SlotSetting.Cycles => settings.Cycles,
                SlotSetting.RestAfterCharging => settings.ChargeRestMinutes,
                SlotSetting.RestAfterDischarging => settings.DischargeRestMinutes,
                SlotSetting.DeltaPeak => settings.DeltaPeakMv,
                SlotSetting.TrickleCurrent => settings.TrickleCurrentMa,
                SlotSetting.TrickleTime => (int)settings.TrickleTime,
                SlotSetting.RestartVoltage => settings.RestartVoltageMv,
                SlotSetting.CutOffTemperature => settings.CutTemperature,
                SlotSetting.TimeLimit => settings.CutTimeMinutes,
                _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
            };
        }

        /// <summary>
        /// Another battery type or mode also resets the voltages that have other limits then. The voltages of the old battery type
        /// could be dangerous for the new one. A mode that means something else for the new battery type becomes Charge.
        /// </summary>
        internal SlotSettings With(SlotSetting setting, int value)
        {
            return setting switch
            {
                SlotSetting.BatteryType => settings.WithBatteryType((BatteryType)value),
                SlotSetting.Mode => settings.WithMode((ChargeMode)value),
                SlotSetting.CapacityLimit => settings with { CapacityMah = value },
                SlotSetting.ChargeCurrent => settings with { ChargeCurrentMa = value },
                SlotSetting.ChargeEndVoltage => settings with { ChargeCutoffMv = value },
                SlotSetting.ChargeEndCurrent => settings with { ChargeEndCurrentMa = value },
                SlotSetting.DischargeCurrent => settings with { DischargeCurrentMa = value },
                SlotSetting.DischargeEndVoltage => settings with { DischargeCutoffMv = value },
                SlotSetting.DischargeEndCurrent => settings with { DischargeEndCurrentMa = value },
                SlotSetting.CycleMode => settings with { CycleMode = (CycleMode)value },
                SlotSetting.Cycles => settings with { Cycles = value },
                SlotSetting.RestAfterCharging => settings with { ChargeRestMinutes = value },
                SlotSetting.RestAfterDischarging => settings with { DischargeRestMinutes = value },
                SlotSetting.DeltaPeak => settings with { DeltaPeakMv = value },
                SlotSetting.TrickleCurrent => settings with { TrickleCurrentMa = value },
                SlotSetting.TrickleTime => settings with { TrickleTime = (TrickleTime)value },
                SlotSetting.RestartVoltage => settings with { RestartVoltageMv = value },
                SlotSetting.CutOffTemperature => settings with { CutTemperature = value },
                SlotSetting.TimeLimit => settings with { CutTimeMinutes = value },
                _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
            };
        }

        /// <summary>
        /// Only helps the user to enter a correct value. <see cref="SettingsValidator"/> decides what is written, and a test makes sure
        /// that both agree.
        /// </summary>
        /// <returns>Null if the setting is not a number, or if nothing is known about the battery type.</returns>
        internal AllowedRange? GetRange(SlotSetting setting)
        {
            if (!SettingsValidator.IsWritable(settings.BatteryType))
            {
                return null;
            }

            var limits = BatteryLimits.For(settings.BatteryType);

            return setting switch
            {
                SlotSetting.CapacityLimit => new AllowedRange(0, BatteryLimits.MaximumCapacityMah),
                SlotSetting.ChargeCurrent => new AllowedRange(BatteryLimits.MinimumCurrentMa, limits.MaximumChargeCurrentMa),
                SlotSetting.ChargeEndVoltage => CreateRange(limits.ChargeCutoffFor(settings.Mode)),
                SlotSetting.ChargeEndCurrent => new AllowedRange(0, settings.ChargeCurrentMa),
                SlotSetting.DischargeCurrent => new AllowedRange(BatteryLimits.MinimumCurrentMa, BatteryLimits.MaximumDischargeCurrentMa),
                SlotSetting.DischargeEndVoltage => CreateRange(limits.DischargeCutoff),
                SlotSetting.DischargeEndCurrent => new AllowedRange(0, settings.DischargeCurrentMa),
                SlotSetting.Cycles => new AllowedRange(BatteryLimits.MinimumCycles, BatteryLimits.MaximumCycles),
                SlotSetting.RestAfterCharging or SlotSetting.RestAfterDischarging => new AllowedRange(0, BatteryLimits.MaximumRestMinutes),
                SlotSetting.DeltaPeak => new AllowedRange(BatteryLimits.MinimumDeltaPeakMv, BatteryLimits.MaximumDeltaPeakMv),
                SlotSetting.TrickleCurrent => new AllowedRange(
                    0, BatteryLimits.MaximumTrickleCurrentMa, Step: BatteryLimits.TrickleCurrentStepMa),
                SlotSetting.RestartVoltage => CreateRange(limits.Restart) with { AllowsZero = true },
                SlotSetting.CutOffTemperature when Enum.IsDefined(settings.TemperatureUnit) =>
                    CreateRange(BatteryLimits.CutTemperatureFor(settings.TemperatureUnit)),
                SlotSetting.TimeLimit => new AllowedRange(0, BatteryLimits.MaximumCutTimeMinutes),
                _ => null,
            };
        }

        /// <summary>True if the setting matters for the current program. All others are only shown under "More settings".</summary>
        internal bool IsImportant(SlotSetting setting)
        {
            var program = settings.Program;
            var charges = program != SlotProgram.Discharge;
            var discharges = program != SlotProgram.Charge;

            return setting switch
            {
                SlotSetting.BatteryType or SlotSetting.Mode or SlotSetting.CapacityLimit => true,
                SlotSetting.CutOffTemperature or SlotSetting.TimeLimit => true,
                SlotSetting.ChargeCurrent or SlotSetting.ChargeEndVoltage => charges,
                SlotSetting.DischargeCurrent => discharges,
                SlotSetting.DischargeEndVoltage => discharges && program != SlotProgram.Storage,
                SlotSetting.CycleMode or SlotSetting.Cycles => program == SlotProgram.Cycle,
                SlotSetting.DeltaPeak => charges && settings.BatteryType is BatteryType.NiMh or BatteryType.NiCd or BatteryType.Eneloop,
                SlotSetting.TrickleCurrent => charges && !settings.BatteryType.IsLithium,
                _ => false,
            };
        }

        #endregion

        #region Private Methods

        private SlotSettings WithBatteryType(BatteryType type)
        {
            if (type == settings.BatteryType)
            {
                return settings;
            }

            var limits = BatteryLimits.For(type);

            // Storage and break-in share a code. The slot must not begin a break-in only because the battery type has changed.
            var mode = type.GetProgram(settings.Mode) == settings.Program ? settings.Mode : ChargeMode.Charge;

            return settings with
            {
                BatteryType = type,
                Mode = mode,
                ChargeCutoffMv = limits.ChargeCutoffFor(mode).Default,
                DischargeCutoffMv = limits.DischargeCutoff.Default,
                RestartVoltageMv = settings.RestartVoltageMv == SlotSettings.RestartOff ? SlotSettings.RestartOff : limits.Restart.Default,
            };
        }

        private SlotSettings WithMode(ChargeMode mode)
        {
            var changed = settings with { Mode = mode };

            // Nothing is known about the voltages of an unknown battery type. It cannot be written anyway.
            if (!Enum.IsDefined(settings.BatteryType))
            {
                return changed;
            }

            var limits = BatteryLimits.For(settings.BatteryType);
            var range = limits.ChargeCutoffFor(mode);

            return range == limits.ChargeCutoffFor(settings.Mode) ? changed : changed with { ChargeCutoffMv = range.Default };
        }

        #endregion
    }

    #region Private Methods

    private static AllowedRange CreateRange(ValueRange range) => new(range.Minimum, range.Maximum);

    #endregion
}
