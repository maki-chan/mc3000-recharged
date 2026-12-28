using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Cli.Output;

/// <summary>One reading as a single line, for files, pipes, and terminals without control sequences.</summary>
internal static class MonitorLine
{
    #region Internal Methods

    internal static string Format(SlotReading reading)
    {
        var time = $"{reading.Timestamp.ToLocalTime():HH:mm:ss.fff}";

        if (reading.Data is not { } data)
        {
            return $"{time}  Warning: Slot {reading.Slot + 1}: {reading.Error?.Message}";
        }

        var voltage = data.VoltageMv / DisplayUnits.MilliPerUnit;
        var current = data.CurrentMa / DisplayUnits.MilliPerUnit;
        var temperature = data.TemperatureUnit.FromCelsius(data.BatteryTemperatureC);

        return $"{time}  Slot {data.Slot + 1}: {data.BatteryType,-7} {SlotStatusText.For(data.Status),-10} {data.Elapsed:hh\\:mm\\:ss} "
            + $"{voltage,6:0.000} V {current,6:0.000} A {data.CapacityMah,7:0.0} mAh "
            + $"{temperature,5:0.0} {data.TemperatureUnit.Symbol} {ResistanceText.For(data),4} mΩ";
    }

    #endregion
}
