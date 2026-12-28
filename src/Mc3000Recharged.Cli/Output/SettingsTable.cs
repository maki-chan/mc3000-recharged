using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Output;

/// <summary>The programs of the slots side by side, one column per slot.</summary>
internal static class SettingsTable
{
    #region Constants

    private const byte NiZnAndRamDischarge = 2;
    private const byte NiZnAndRamCycle = 3;

    #endregion

    #region Internal Methods

    internal static Table Create(IReadOnlyList<SlotSettingsReport> reports, TableBorder border)
    {
        var table = new Table { Border = border };
        table.AddColumn("");

        foreach (var report in reports)
        {
            table.AddColumn(new TableColumn(new Text($"Slot {report.Slot + 1}", Theme.Heading)));
        }

        Add("Battery", settings => settings.BatteryType.ToString());
        Add("Mode", ModeText);
        table.AddRow([Name("Running"), .. reports.Select(report => new Text(report.IsBusy ? "yes" : "no"))]);
        Add("Capacity limit", settings => ValueOrOff(settings.CapacityMah, SlotSettings.CapacityUnlimited, "mAh"));
        Add("Charge current", settings => $"{settings.ChargeCurrentMa} mA");
        Add("Charge cutoff", settings => $"{settings.ChargeCutoffMv} mV");
        Add("Charge end current", settings => $"{settings.ChargeEndCurrentMa} mA");
        Add("Discharge current", settings => $"{settings.DischargeCurrentMa} mA");
        Add("Discharge cutoff", settings => $"{settings.DischargeCutoffMv} mV");
        Add("Discharge end current", settings => $"{settings.DischargeEndCurrentMa} mA");
        Add("Cycles", settings => $"{settings.Cycles}");
        Add("Cycle mode", settings => settings.CycleMode.ToString());
        Add("Rest after charging", settings => $"{settings.ChargeRestMinutes} min");
        Add("Rest after discharging", settings => $"{settings.DischargeRestMinutes} min");
        Add("Cut temperature", settings => $"{settings.CutTemperature} {settings.TemperatureUnit.Symbol}");
        Add("Cut time", settings => $"{settings.CutTimeMinutes} min");
        Add("Delta peak", settings => $"{settings.DeltaPeakMv} mV");
        Add("Trickle current", settings => $"{settings.TrickleCurrentMa} mA");
        Add("Trickle time", TrickleTimeText, settings => settings.TrickleTime.IsKnown ? Style.Plain : Theme.Warning);
        Add("Restart voltage", settings => ValueOrOff(settings.RestartVoltageMv, SlotSettings.RestartOff, "mV"));

        return table;

        void Add(string name, Func<SlotSettings, string> text, Func<SlotSettings, Style>? style = null)
        {
            table.AddRow([Name(name), .. reports.Select(report => new Text(text(report.Settings), style?.Invoke(report.Settings)))]);
        }
    }

    #endregion

    #region Private Methods

    private static Text Name(string name) => new(name, Theme.Heading);

    private static string ValueOrOff(int value, int off, string unit) => value == off ? "off" : $"{value} {unit}";

    private static string TrickleTimeText(SlotSettings settings)
    {
        return settings.TrickleTime.IsKnown ? settings.TrickleTime.ToString() : $"Unknown ({(byte)settings.TrickleTime})";
    }

    private static string ModeText(SlotSettings settings)
    {
        // These types have fewer modes, so the codes after Refresh have another meaning, see ChargeMode.
        if (settings.BatteryType is (BatteryType.NiZn or BatteryType.Ram) && settings.Mode > ChargeMode.Refresh)
        {
            return (byte)settings.Mode switch
            {
                NiZnAndRamDischarge => "Discharge",
                NiZnAndRamCycle => "Cycle",
                _ => $"Unknown ({(byte)settings.Mode})",
            };
        }

        if (settings.Mode == ChargeMode.StorageOrBreakIn)
        {
            return settings.BatteryType.IsLithium ? "Storage" : "Break-in";
        }

        return settings.Mode.ToString();
    }

    #endregion
}
