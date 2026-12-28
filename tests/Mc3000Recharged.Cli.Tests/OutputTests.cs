using System.Text.RegularExpressions;
using Mc3000Recharged.Cli.Tests.Support;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.Cli.Tests;

public sealed class OutputTests
{
    #region Constants

    private const string Escape = "\e";

    #endregion

    #region Fields

    private static readonly ChargerException Failure = new("Cannot open [red]HID[/] device [0]");

    #endregion

    #region Public Methods

    [Fact]
    public async Task Info_SupportedDevice_ShowsDevice()
    {
        var run = await CliRun.RedirectedAsync("info", new FakeConnector());

        run.ExitCode.Should().Be(ExitCode.Success);
        run.Out.Should().MatchRegex(@"Device type\s+100083");
        run.Out.Should().MatchRegex(@"Firmware\s+1\.25");
        run.Out.Should().MatchRegex(@"Temperature unit\s+°C");
        run.Out.Should().MatchRegex(@"Can be written\s+yes");
        run.Error.Should().BeEmpty();
    }

    [Fact]
    public async Task Info_OldFirmware_WarnsOnStandardError()
    {
        var charger = new SimulatedCharger(
            new SimulatedChargerOptions { Firmware = new Version(1, 11), Access = TransportAccess.ReadOnly });

        var run = await CliRun.RedirectedAsync("info", new FakeConnector { Charger = charger });

        run.ExitCode.Should().Be(ExitCode.Success);
        run.Out.Should().MatchRegex(@"Can be written\s+no");
        run.Error.Trim().Should().Be("Warning: Settings can only be written with firmware 1.12 or newer.");
    }

    [Theory]
    [InlineData("info", @"Temperature unit\s+°F")]
    [InlineData("settings", @"Cut temperature\s+113 °F\s+113 °F\s+113 °F\s+113 °F")]
    [InlineData("slots", @"(?m)^1\s.*\s73\.4 °F\s")]
    [InlineData("monitor --duration 1", @"Slot 1: .* 73\.4 °F ")]
    public async Task Output_Fahrenheit_ShowsUnitOfCharger(string arguments, string pattern)
    {
        var connector = new FakeConnector();
        connector.Charger.Insert(0, null);
        connector.Charger.TemperatureUnit = TemperatureUnit.Fahrenheit;

        var run = await CliRun.RedirectedAsync(arguments, connector);

        run.Out.Should().MatchRegex(pattern);
    }

    [Theory]
    [InlineData("slots", @"(?m)^1\s.*\s-4\.6 °C\s")]
    [InlineData("monitor --duration 1", @"Slot 1: .* -4\.6 °C ")]
    public async Task Output_Frost_ShowsTemperatureBelowZero(string arguments, string pattern)
    {
        var connector = new FakeConnector();
        connector.Charger.Insert(0, null);
        connector.Charger.AmbientTemperatureC = -4.6;

        var run = await CliRun.RedirectedAsync(arguments, connector);

        run.Out.Should().MatchRegex(pattern);
    }

    [Fact]
    public async Task Slots_AllSlots_ShowsOneRowPerSlot()
    {
        var run = await CliRun.RedirectedAsync("slots", new FakeConnector());
        var lines = run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        lines.Should().HaveCount(5);
        lines[0].Should().MatchRegex(@"^Slot\s+Battery\s+Status\s+Time\s+V\s+A\s+mAh\s+Temp\.\s+mΩ$");
        lines[1].Should().MatchRegex(@"^1\s+LiIon\s+Charge\s+00:00:0\d\s+3\.7\d\d\s+1\.000\s");
        lines[4].Should().StartWith("4");
    }

    [Theory]
    [InlineData(133, "Error: CheckVoltage")]
    [InlineData(139, "Error: ReversePolarity")]
    public async Task Slots_SlotWithError_NamesErrorInText(byte code, string text)
    {
        var connector = new FakeConnector();
        connector.Charger.SetError(1, (SlotStatus)code);

        var run = await CliRun.RedirectedAsync("slots", connector);

        run.Out.Should().Contain(text);
    }

    [Theory]
    [InlineData("slots", @"^1 .+ -\s*$")]
    [InlineData("monitor --duration 1", @"Slot 1: .+ °C +- mΩ")]
    public async Task Output_ResistanceNotMeasured_ShowsDash(string arguments, string pattern)
    {
        var connector = new FakeConnector();
        connector.Charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5, resistanceMilliohm: 65535));

        var run = await CliRun.RedirectedAsync(arguments, connector);

        run.Out.Split('\n').Should().Contain(line => Regex.IsMatch(line, pattern));
        run.Out.Should().NotContain("65535");
    }

    [Fact]
    public async Task Settings_AllSlots_ShowsOneColumnPerSlot()
    {
        var run = await CliRun.RedirectedAsync("settings", new FakeConnector());

        run.ExitCode.Should().Be(ExitCode.Success);
        run.Out.Should().MatchRegex(@"Slot 1\s+Slot 2\s+Slot 3\s+Slot 4");
        run.Out.Should().MatchRegex(@"Mode\s+Charge\s+Discharge\s+Cycle\s+Storage");
        run.Out.Should().MatchRegex(@"Charge cutoff\s+4200 mV\s+4200 mV\s+1650 mV\s+3300 mV");
    }

    [Fact]
    public async Task Settings_ZeroValues_ShowsOff()
    {
        var connector = new FakeConnector();
        var settings = SimulatedCharger.CreateSettings(BatteryType.LiIon);
        connector.Charger.Insert(0, null, settings with { CapacityMah = 0, RestartVoltageMv = 0 });

        var run = await CliRun.RedirectedAsync("settings", connector);

        run.Out.Should().MatchRegex(@"Capacity limit\s+off\s+2000 mAh");
        run.Out.Should().MatchRegex(@"Restart voltage\s+off\s+4150 mV");
    }

    [Theory]
    [InlineData(BatteryType.NiZn, 0, "Charge")]
    [InlineData(BatteryType.NiZn, 1, "Refresh")]
    [InlineData(BatteryType.NiZn, 2, "Discharge")]
    [InlineData(BatteryType.Ram, 3, "Cycle")]
    [InlineData(BatteryType.Ram, 4, "Unknown \\(4\\)")]
    [InlineData(BatteryType.NiMh, 2, "Break-in")]
    [InlineData(BatteryType.NiMh, 3, "Discharge")]
    public async Task Settings_ModeCode_ShowsMeaningForBatteryType(BatteryType type, byte mode, string expected)
    {
        var connector = new FakeConnector();
        connector.Charger.Insert(0, null, SimulatedCharger.CreateSettings(type) with { Mode = (ChargeMode)mode });

        var run = await CliRun.RedirectedAsync("settings", connector);

        run.Out.Should().MatchRegex($@"Mode\s+{expected}\s");
    }

    [Theory]
    [InlineData("info")]
    [InlineData("slots")]
    [InlineData("settings")]
    [InlineData("--help")]
    [InlineData("bogus")]
    public async Task AllCommands_WithoutTerminalOrWithNoColor_WriteNoControlSequences(string arguments)
    {
        var redirected = await CliRun.RedirectedAsync(arguments, new FakeConnector());
        var noColor = await CliRun.OnTerminalWithNoColorAsync(arguments, new FakeConnector());

        (redirected.Out + redirected.Error).Should().NotBeEmpty().And.NotContain(Escape);
        (noColor.Out + noColor.Error).Should().NotBeEmpty().And.NotContain(Escape);
    }

    [Fact]
    public async Task Monitor_WithoutTerminalOrWithNoColor_WritesNoControlSequences()
    {
        var redirected = await CliRun.UntilAsync("monitor", new FakeConnector(), CliRun.Redirected, IsMeasured);
        var noColor = await CliRun.UntilAsync("monitor", new FakeConnector(), CliRun.TerminalWithNoColor, IsMeasured);

        (redirected.Out + redirected.Error).Should().NotContain(Escape);
        (noColor.Out + noColor.Error).Should().NotContain(Escape);

        static bool IsMeasured(string text) => text.Contains("LiIon");
    }

    [Fact]
    public async Task Slots_ChargerError_GoesToStandardErrorAndKeepsBrackets()
    {
        var run = await CliRun.RedirectedAsync("slots", new FakeConnector { Failure = Failure });

        run.ExitCode.Should().Be(ExitCode.ChargerError);
        run.Out.Should().BeEmpty();
        run.Error.Trim().Should().Be($"Error: {Failure.Message}");
    }

    [Fact]
    public async Task Slots_ChargerErrorOnTerminal_IsRedAndSaysError()
    {
        var run = await CliRun.OnColorTerminalAsync("slots", new FakeConnector { Failure = Failure });

        run.Out.Should().BeEmpty();
        run.Error.Should().Contain($"{Escape}[91mError: {Failure.Message}");
    }

    [Fact]
    public async Task Info_WarningOnTerminal_IsYellowAndSaysWarning()
    {
        var charger = new SimulatedCharger(
            new SimulatedChargerOptions { Firmware = new Version(1, 11), Access = TransportAccess.ReadOnly });

        var run = await CliRun.OnColorTerminalAsync("info", new FakeConnector { Charger = charger });

        run.Error.Should().Contain($"{Escape}[93mWarning: ");
    }

    [Fact]
    public async Task Slots_CommandFinished_ClosesConnection()
    {
        var connector = new FakeConnector();

        await CliRun.RedirectedAsync("slots", connector);

        connector.Charger.IsConnected.Should().BeFalse();
    }

    #endregion
}
