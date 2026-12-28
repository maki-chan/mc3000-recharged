using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Output;

internal static class InfoTable
{
    #region Internal Methods

    internal static Table Create(SystemInfo info, TableBorder border)
    {
        var table = new Table { Border = border, ShowHeaders = false };
        table.AddColumn("").AddColumn("");
        Add("Device type", info.DeviceType);
        Add("Firmware", info.Firmware.ToString());
        Add("Hardware", $"{info.Hardware} (raw)");
        Add("Minimum input", $"{info.MinimumInput} (raw)");
        Add("Temperature unit", info.TemperatureUnit.Symbol);
        Add("Can be written", info.SupportsWriting ? "yes" : "no", info.SupportsWriting ? Theme.Success : Theme.Warning);

        return table;

        void Add(string name, string value, Style? style = null)
        {
            table.AddRow(new Text(name, Theme.Heading), new Text(value, style));
        }
    }

    #endregion
}
