using System.Collections.ObjectModel;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Tests.Support;

internal static class TestData
{
    #region Fields

    /// <summary>The settings behind the documented write request.</summary>
    internal static readonly SlotSettings VectorSettings = new()
    {
        BatteryType = BatteryType.LiIon,
        Mode = ChargeMode.Charge,
        CapacityMah = 2000,
        ChargeCurrentMa = 1000,
        DischargeCurrentMa = 500,
        DischargeCutoffMv = 3000,
        ChargeCutoffMv = 4200,
        ChargeEndCurrentMa = 100,
        DischargeEndCurrentMa = 250,
        Cycles = 1,
        ChargeRestMinutes = 10,
        DischargeRestMinutes = 10,
        CycleMode = CycleMode.ChargeDischarge,
        DeltaPeakMv = 3,
        TrickleCurrentMa = 0,
        TrickleTime = TrickleTime.Off,
        CutTemperatureC = 45,
        CutTimeMinutes = 180,
        RestartVoltageMv = 4150,
    };

    /// <summary>For tests that start the slots with whatever settings they have.</summary>
    internal static readonly IReadOnlyDictionary<int, SlotSettings> NothingExpected = ReadOnlyDictionary<int, SlotSettings>.Empty;

    #endregion
}
