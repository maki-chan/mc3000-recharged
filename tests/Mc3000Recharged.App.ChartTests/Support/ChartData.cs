using System.Globalization;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ChartTests.Support;

/// <summary>Creates readings and texts for tests of the large chart.</summary>
internal static class ChartData
{
    #region Fields

    internal static readonly ChartTexts Texts = new(
        CultureInfo.InvariantCulture,
        QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => quantity.ToString()),
        ["Slot 1", "Slot 2", "Slot 3", "Slot 4"],
        "Range within {0}");

    #endregion

    #region Internal Methods

    /// <summary>Adds one reading per second.</summary>
    internal static SlotHistory CreateHistory(IEnumerable<int> voltagesMv)
    {
        var history = new SlotHistory(new TimeOrigin());
        var second = 0;

        foreach (var voltage in voltagesMv)
        {
            Add(history, second++, voltage);
        }

        return history;
    }

    internal static void Add(SlotHistory history, double second, int voltageMv, VoltageState state = VoltageState.Live)
    {
        history.Add(DateTimeOffset.UnixEpoch.AddSeconds(second), CreateData(voltageMv), state);
    }

    internal static LiveData CreateData(int voltageMv)
    {
        return new LiveData
        {
            Status = SlotStatus.Charge,
            VoltageMv = voltageMv,
            CurrentMa = 1000,
            CapacityMah = 1946.5m,
            BatteryTemperatureC = 27.5m,
        };
    }

    #endregion
}
