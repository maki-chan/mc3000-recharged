using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Extensions;

/// <summary>How a setting is shown.</summary>
internal static class SlotSettingExtensions
{
    #region Fields

    private static readonly ValueFormat Volts = new("V", IsMilli: true);
    private static readonly ValueFormat Millivolts = new("mV");
    private static readonly ValueFormat Amperes = new("A", IsMilli: true);
    private static readonly ValueFormat Milliamperes = new("mA");
    private static readonly ValueFormat MilliampereHours = new("mAh");
    private static readonly ValueFormat Minutes = new("min");
    private static readonly ValueFormat Number = new("");

    #endregion

    extension(SlotSetting setting)
    {
        #region Properties

        internal TextKey Text => setting switch
        {
            SlotSetting.BatteryType => TextKey.BatteryType,
            SlotSetting.Mode => TextKey.Mode,
            SlotSetting.CapacityLimit => TextKey.CapacityLimit,
            SlotSetting.ChargeCurrent => TextKey.ChargeCurrent,
            SlotSetting.ChargeEndVoltage => TextKey.ChargeEndVoltage,
            SlotSetting.ChargeEndCurrent => TextKey.ChargeEndCurrent,
            SlotSetting.DischargeCurrent => TextKey.DischargeCurrent,
            SlotSetting.DischargeEndVoltage => TextKey.DischargeEndVoltage,
            SlotSetting.DischargeEndCurrent => TextKey.DischargeEndCurrent,
            SlotSetting.CycleMode => TextKey.CycleMode,
            SlotSetting.Cycles => TextKey.Cycles,
            SlotSetting.RestAfterCharging => TextKey.RestAfterCharging,
            SlotSetting.RestAfterDischarging => TextKey.RestAfterDischarging,
            SlotSetting.DeltaPeak => TextKey.DeltaPeak,
            SlotSetting.TrickleCurrent => TextKey.TrickleCurrent,
            SlotSetting.TrickleTime => TextKey.TrickleTime,
            SlotSetting.RestartVoltage => TextKey.RestartVoltage,
            SlotSetting.CutOffTemperature => TextKey.CutOffTemperature,
            SlotSetting.TimeLimit => TextKey.TimeLimit,
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
        };

        /// <summary>What 0 means if it is not an ordinary value.</summary>
        internal TextKey? ZeroText => setting switch
        {
            SlotSetting.CapacityLimit or SlotSetting.TimeLimit => TextKey.ZeroIsUnlimited,
            SlotSetting.RestartVoltage => TextKey.ZeroIsOff,
            _ => null,
        };

        #endregion

        #region Internal Methods

        /// <param name="unit">The unit that the charger is set to.</param>
        internal ValueFormat GetFormat(TemperatureUnit unit)
        {
            return setting switch
            {
                SlotSetting.CapacityLimit => MilliampereHours,
                SlotSetting.ChargeCurrent or SlotSetting.ChargeEndCurrent => Amperes,
                SlotSetting.DischargeCurrent or SlotSetting.DischargeEndCurrent => Amperes,
                SlotSetting.ChargeEndVoltage or SlotSetting.DischargeEndVoltage or SlotSetting.RestartVoltage => Volts,
                SlotSetting.RestAfterCharging or SlotSetting.RestAfterDischarging or SlotSetting.TimeLimit => Minutes,
                SlotSetting.DeltaPeak => Millivolts,
                SlotSetting.TrickleCurrent => Milliamperes,
                SlotSetting.CutOffTemperature => new ValueFormat(unit.Symbol),
                _ => Number,
            };
        }

        #endregion
    }
}
