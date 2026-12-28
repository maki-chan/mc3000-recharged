namespace Mc3000Recharged.Core.Enums;

/// <summary>What a slot is doing, or the error that stopped it.</summary>
public enum SlotStatus : byte
{
    Standby = 0,
    Charge = 1,
    Discharge = 2,
    Rest = 3,
    Finished = 4,
    InputVoltageLow = 128,
    InputVoltageHigh = 129,
    Adc1Error = 130,
    Adc2Error = 131,

    /// <summary>
    /// The battery was taken out while the slot was running. Confirmed with firmware 1.27, whose display says "Connection Break".
    /// The slot is in standby again after about a second. If the contact is only lost for a moment, the error stays until the battery
    /// is taken out.
    /// </summary>
    BatteryBreak = 132,

    /// <summary>
    /// The voltage does not fit the battery type of the slot. Confirmed with firmware 1.27, whose display says "Check Voltage".
    /// </summary>
    CheckVoltage = 133,

    CapacityLimit = 134,
    TimeLimit = 135,
    ChargerTooHot = 136,
    BatteryTooHot = 137,
    OverloadOrShortCircuit = 138,
    ReversePolarity = 139,
}

/// <summary>Groups the status codes.</summary>
public static class SlotStatusExtensions
{
    #region Constants

    private const byte FirstErrorCode = 128;

    #endregion

    extension(SlotStatus status)
    {
        #region Properties

        /// <summary>True for the error codes, which start at 128.</summary>
        public bool IsError => (byte)status >= FirstErrorCode;

        /// <summary>
        /// True unless the slot is known not to be running a program. Undocumented status codes count as working,
        /// so that nothing is written to a slot in an unknown state.
        /// </summary>
        public bool IsWorking => status is not (SlotStatus.Standby or SlotStatus.Finished) && !status.IsError;

        #endregion
    }
}
