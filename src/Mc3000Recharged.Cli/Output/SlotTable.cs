using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Output;

/// <summary>The current measurements, one row per slot.</summary>
internal static class SlotTable
{
    #region Internal Methods

    /// <param name="slots">One entry per slot, null for slots without a measurement yet.</param>
    /// <param name="border">The border of the table.</param>
    internal static Table Create(IReadOnlyList<LiveData?> slots, TableBorder border)
    {
        var table = new Table { Border = border };

        foreach (var name in new[] { "Slot", "Battery", "Status" })
        {
            table.AddColumn(new TableColumn(new Text(name, Theme.Heading)));
        }

        foreach (var name in new[] { "Time", "V", "A", "mAh", "Temp.", "mΩ" })
        {
            table.AddColumn(new TableColumn(new Text(name, Theme.Heading)).RightAligned().NoWrap());
        }

        for (var slot = 0; slot < slots.Count; slot++)
        {
            var number = $"{slot + 1}";

            if (slots[slot] is not { } data)
            {
                table.AddRow(new Text(number), new Text("-", Theme.Muted));

                continue;
            }

            table.AddRow(
                new Text(number),
                new Text(data.BatteryType.ToString()),
                new Text(SlotStatusText.For(data.Status), Theme.For(data.Status)),
                new Text($"{data.Elapsed:hh\\:mm\\:ss}"),
                new Text($"{data.VoltageMv / DisplayUnits.MilliPerUnit:0.000}"),
                new Text($"{data.CurrentMa / DisplayUnits.MilliPerUnit:0.000}"),
                new Text($"{data.CapacityMah:0.0}"),
                new Text($"{data.TemperatureUnit.FromCelsius(data.BatteryTemperatureC):0.0} {data.TemperatureUnit.Symbol}"),
                new Text(ResistanceText.For(data)));
        }

        return table;
    }

    #endregion
}
