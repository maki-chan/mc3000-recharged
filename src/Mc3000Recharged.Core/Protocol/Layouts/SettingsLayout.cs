using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol.Layouts;

/// <summary>Byte positions in the response to <see cref="ChargerCommand.ReadSettings"/>.</summary>
internal static class SettingsLayout
{
    #region Constants

    internal const int IsBusy = 2;
    internal const int BatteryType = 3;
    internal const int Mode = 4;
    internal const int Capacity = 5;
    internal const int ChargeCurrent = 7;
    internal const int DischargeCurrent = 9;
    internal const int DischargeCutoff = 11;
    internal const int ChargeCutoff = 13;
    internal const int ChargeEndCurrent = 15;
    internal const int DischargeEndCurrent = 17;
    internal const int Cycles = 19;
    internal const int ChargeRest = 20;
    internal const int CycleMode = 21;
    internal const int DeltaPeak = 22;

    /// <summary>In steps of <see cref="BatteryLimits.TrickleCurrentStepMa"/>.</summary>
    internal const int TrickleCurrent = 23;

    internal const int RestartVoltage = 24;

    /// <summary>In whole degrees, in the unit of <see cref="TemperatureUnit"/>.</summary>
    internal const int CutTemperature = 26;

    internal const int CutTime = 27;
    internal const int TemperatureUnit = 29;

    /// <summary>Known from firmware 1.27, but always 0 on the real charger so far.</summary>
    internal const int TrickleTime = 30;

    /// <summary>Known from firmware 1.27, but always 0 on the real charger so far.</summary>
    internal const int DischargeRest = 31;

    #endregion
}
