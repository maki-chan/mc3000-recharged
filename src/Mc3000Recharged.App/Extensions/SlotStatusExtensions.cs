using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Extensions;

/// <summary>How a slot status is shown.</summary>
internal static class SlotStatusExtensions
{
    extension(SlotStatus status)
    {
        #region Properties

        internal StatusKind Kind => status switch
        {
            SlotStatus.Standby => StatusKind.Standby,
            SlotStatus.Charge => StatusKind.Charging,
            SlotStatus.Discharge => StatusKind.Discharging,
            SlotStatus.Rest => StatusKind.Resting,
            SlotStatus.Finished => StatusKind.Finished,
            _ => status.IsError ? StatusKind.Error : StatusKind.Idle,
        };

        /// <summary>The text for a known status, or <see cref="TextKey.StatusUnknown"/>, which needs the number of the status.</summary>
        internal TextKey Text => status switch
        {
            SlotStatus.Standby => TextKey.StatusStandby,
            SlotStatus.Charge => TextKey.StatusCharging,
            SlotStatus.Discharge => TextKey.StatusDischarging,
            SlotStatus.Rest => TextKey.StatusResting,
            SlotStatus.Finished => TextKey.StatusFinished,
            SlotStatus.InputVoltageLow => TextKey.StatusInputVoltageLow,
            SlotStatus.InputVoltageHigh => TextKey.StatusInputVoltageHigh,
            SlotStatus.Adc1Error => TextKey.StatusAdc1Error,
            SlotStatus.Adc2Error => TextKey.StatusAdc2Error,
            SlotStatus.BatteryBreak => TextKey.StatusBatteryBreak,
            SlotStatus.CheckBattery => TextKey.StatusCheckBattery,
            SlotStatus.CapacityLimit => TextKey.StatusCapacityLimit,
            SlotStatus.TimeLimit => TextKey.StatusTimeLimit,
            SlotStatus.ChargerTooHot => TextKey.StatusChargerTooHot,
            SlotStatus.BatteryTooHot => TextKey.StatusBatteryTooHot,
            SlotStatus.OverloadOrShortCircuit => TextKey.StatusOverloadOrShortCircuit,
            SlotStatus.ReversePolarity => TextKey.StatusReversePolarity,
            _ => TextKey.StatusUnknown,
        };

        #endregion
    }
}
