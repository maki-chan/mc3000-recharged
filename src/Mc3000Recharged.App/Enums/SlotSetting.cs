namespace Mc3000Recharged.App.Enums;

/// <summary>
/// The settings of a slot that can be changed. Changes are applied in this order: the battery type and the mode come first,
/// because they replace voltages that no longer fit.
/// </summary>
internal enum SlotSetting
{
    BatteryType,
    Mode,
    CapacityLimit,
    ChargeCurrent,
    ChargeEndVoltage,
    ChargeEndCurrent,
    DischargeCurrent,
    DischargeEndVoltage,
    DischargeEndCurrent,
    CycleMode,
    Cycles,
    RestAfterCharging,
    RestAfterDischarging,
    DeltaPeak,
    TrickleCurrent,
    TrickleTime,
    RestartVoltage,
    CutOffTemperature,
    TimeLimit,
}
