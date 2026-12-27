using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol.Layouts;

/// <summary>Byte positions in a <see cref="ChargerCommand.WriteSettings"/> request. The slot is in <see cref="RequestLayout"/>.</summary>
internal static class WriteLayout
{
    #region Constants

    internal const int BatteryType = 5;
    internal const int Capacity = 6;
    internal const int Mode = 8;
    internal const int ChargeCurrent = 9;
    internal const int DischargeCurrent = 11;
    internal const int DischargeCutoff = 13;
    internal const int ChargeCutoff = 15;
    internal const int ChargeEndCurrent = 17;
    internal const int DischargeEndCurrent = 19;
    internal const int Cycles = 21;
    internal const int ChargeRest = 22;
    internal const int DischargeRest = 23;
    internal const int CycleMode = 24;
    internal const int DeltaPeak = 25;

    /// <summary>In steps of <see cref="BatteryLimits.TrickleCurrentStepMa"/>.</summary>
    internal const int TrickleCurrent = 26;

    internal const int TrickleTime = 27;
    internal const int CutTemperature = 28;
    internal const int CutTime = 29;
    internal const int RestartVoltage = 31;

    /// <summary>Number of data bytes, from the slot to the restart voltage.</summary>
    internal const int DataLength = 29;

    #endregion
}
