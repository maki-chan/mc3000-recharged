using Mc3000Recharged.Cli.Tests.Support;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.Cli.Tests;

public sealed class OutputTests
{
    #region Constants

    private const char Escape = '\e';

    #endregion

    #region Fields

    private static readonly ChargerException Failure = new("Cannot open [red]HID[/] device [0]");

    #endregion

    #region Public Methods

    [Fact]
    public async Task Info_SupportedDevice_ShowsDevice()
    {
        var run = await CliRun.RedirectedAsync("info", new FakeConnector());

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Matches(@"Device type\s+100083", run.Out);
        Assert.Matches(@"Firmware\s+1\.25", run.Out);
        Assert.Matches(@"Can be written\s+yes", run.Out);
        Assert.Empty(run.Error);
    }

    [Fact]
    public async Task Info_OldFirmware_WarnsOnStandardError()
    {
        var charger = new SimulatedCharger(
            new SimulatedChargerOptions { Firmware = new Version(1, 11), Access = TransportAccess.ReadOnly });

        var run = await CliRun.RedirectedAsync("info", new FakeConnector { Charger = charger });

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Matches(@"Can be written\s+no", run.Out);
        Assert.Equal("Warning: Settings can only be written with firmware 1.12 or newer.", run.Error.Trim());
    }

    [Fact]
    public async Task Slots_AllSlots_ShowsOneRowPerSlot()
    {
        var run = await CliRun.RedirectedAsync("slots", new FakeConnector());

        var lines = run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(5, lines.Length);
        Assert.Matches(@"^Slot\s+Battery\s+Status\s+Time\s+V\s+A\s+mAh\s+°C\s+mΩ$", lines[0]);
        Assert.Matches(@"^1\s+LiIon\s+Charge\s+00:00:0\d\s+3\.7\d\d\s+1\.000\s", lines[1]);
        Assert.StartsWith("4", lines[4]);
    }

    [Fact]
    public async Task Slots_SlotWithError_NamesErrorInText()
    {
        var connector = new FakeConnector();
        connector.Charger.SetError(1, SlotStatus.ReversePolarity);

        var run = await CliRun.RedirectedAsync("slots", connector);

        Assert.Contains("Error: ReversePolarity", run.Out);
    }

    [Fact]
    public async Task Settings_AllSlots_ShowsOneColumnPerSlot()
    {
        var run = await CliRun.RedirectedAsync("settings", new FakeConnector());

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Matches(@"Slot 1\s+Slot 2\s+Slot 3\s+Slot 4", run.Out);
        Assert.Matches(@"Mode\s+Charge\s+Discharge\s+Cycle\s+Storage", run.Out);
        Assert.Matches(@"Charge cutoff\s+4200 mV\s+4200 mV\s+1650 mV\s+3300 mV", run.Out);
    }

    [Fact]
    public async Task Settings_ZeroValues_ShowsOff()
    {
        var connector = new FakeConnector();
        var settings = SimulatedCharger.CreateSettings(BatteryType.LiIon);
        connector.Charger.Insert(0, null, settings with { CapacityMah = 0, RestartVoltageMv = 0 });

        var run = await CliRun.RedirectedAsync("settings", connector);

        Assert.Matches(@"Capacity limit\s+off\s+2000 mAh", run.Out);
        Assert.Matches(@"Restart voltage\s+off\s+4150 mV", run.Out);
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

        Assert.Matches($@"Mode\s+{expected}\s", run.Out);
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

        Assert.NotEmpty(redirected.Out + redirected.Error);
        Assert.NotEmpty(noColor.Out + noColor.Error);
        Assert.DoesNotContain(Escape, redirected.Out + redirected.Error);
        Assert.DoesNotContain(Escape, noColor.Out + noColor.Error);
    }

    [Fact]
    public async Task Monitor_WithoutTerminalOrWithNoColor_WritesNoControlSequences()
    {
        var redirected = await CliRun.UntilAsync("monitor", new FakeConnector(), CliRun.Redirected, IsMeasured);
        var noColor = await CliRun.UntilAsync("monitor", new FakeConnector(), CliRun.TerminalWithNoColor, IsMeasured);

        Assert.DoesNotContain(Escape, redirected.Out + redirected.Error);
        Assert.DoesNotContain(Escape, noColor.Out + noColor.Error);

        static bool IsMeasured(string text) => text.Contains("LiIon");
    }

    [Fact]
    public async Task Slots_ChargerError_GoesToStandardErrorAndKeepsBrackets()
    {
        var run = await CliRun.RedirectedAsync("slots", new FakeConnector { Failure = Failure });

        Assert.Equal(ExitCode.ChargerError, run.ExitCode);
        Assert.Empty(run.Out);
        Assert.Equal($"Error: {Failure.Message}", run.Error.Trim());
    }

    [Fact]
    public async Task Slots_ChargerErrorOnTerminal_IsRedAndSaysError()
    {
        var run = await CliRun.OnColorTerminalAsync("slots", new FakeConnector { Failure = Failure });

        Assert.Empty(run.Out);
        Assert.Contains($"{Escape}[91mError: {Failure.Message}", run.Error);
    }

    [Fact]
    public async Task Info_WarningOnTerminal_IsYellowAndSaysWarning()
    {
        var charger = new SimulatedCharger(
            new SimulatedChargerOptions { Firmware = new Version(1, 11), Access = TransportAccess.ReadOnly });

        var run = await CliRun.OnColorTerminalAsync("info", new FakeConnector { Charger = charger });

        Assert.Contains($"{Escape}[93mWarning: ", run.Error);
    }

    [Fact]
    public async Task Slots_CommandFinished_ClosesConnection()
    {
        var connector = new FakeConnector();

        await CliRun.RedirectedAsync("slots", connector);

        Assert.False(connector.Charger.IsConnected);
    }

    #endregion
}
