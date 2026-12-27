using System.Diagnostics;
using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Tests.Support;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Cli.Tests;

public sealed class ArgumentTests
{
    #region Public Methods

    [Theory]
    [InlineData("", "No command given.")]
    [InlineData("bogus", "bogus")]
    [InlineData("-v", "'v'")]
    [InlineData("-v slots", "'v'")]
    [InlineData("slots --simulate -V", "'V'")]
    [InlineData("Slots --simulate", "Slots")]
    [InlineData("slots extra --simulate", "extra")]
    [InlineData("slots settings", "settings")]
    [InlineData("slots --simulat", "simulat")]
    [InlineData("slots --Simulate", "Simulate")]
    [InlineData("slots --simulate -- extra", "Unexpected arguments after '--'.")]
    [InlineData("slots --speed 60", "--speed needs --simulate.")]
    [InlineData("slots --simulate --speed", "--speed needs a positive number")]
    [InlineData("slots --simulate --duration 3", "duration")]
    [InlineData("monitor --simulate --duration", "--duration needs a positive number")]
    [InlineData("monitor --simulate --high-res --highest-res", "--high-res and --highest-res cannot be used together.")]
    [InlineData("monitor --simulate -R -r", "--high-res and --highest-res cannot be used together.")]
    [InlineData("monitor --simulate -rR", "--high-res and --highest-res cannot be used together.")]
    [InlineData("monitor --simulate --High-Res", "High-Res")]
    [InlineData("slots --simulate --high-res", "high-res")]
    [InlineData("slots --simulate -R", "'R'")]
    public async Task RunAsync_WrongArguments_ReportsErrorWithoutConnecting(string arguments, string message)
    {
        var connector = new FakeConnector();

        var run = await CliRun.RedirectedAsync(arguments, connector);

        Assert.Equal(ExitCode.InvalidArguments, run.ExitCode);
        Assert.Empty(run.Out);
        Assert.StartsWith("Error: ", run.Error);
        Assert.Contains(message, run.Error);
        Assert.Null(connector.Settings);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1,5")]
    [InlineData("1e3")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("100000.1")]
    [InlineData("[red]")]
    public async Task RunAsync_NumberOutsideRange_IsRefused(string number)
    {
        var connector = new FakeConnector();

        var speed = await CliRun.RedirectedAsync($"monitor --simulate --speed {number}", connector);
        var duration = await CliRun.RedirectedAsync($"monitor --simulate --duration {number}", connector);

        Assert.Equal(ExitCode.InvalidArguments, speed.ExitCode);
        Assert.StartsWith("Error: --speed needs a positive number up to 100000.", speed.Error);
        Assert.Equal(ExitCode.InvalidArguments, duration.ExitCode);
        Assert.StartsWith("Error: --duration needs a positive number up to 100000.", duration.Error);
        Assert.Null(connector.Settings);
    }

    [Theory]
    [InlineData("slots", false, 1)]
    [InlineData("slots --simulate", true, 1)]
    [InlineData("slots --simulate --speed 60", true, 60)]
    [InlineData("slots --speed 0.5 --simulate", true, 0.5)]
    [InlineData("slots --simulate --speed 100000", true, 100_000)]
    public async Task RunAsync_ValidOptions_ReachConnector(string arguments, bool simulate, double speed)
    {
        var connector = new FakeConnector();

        var run = await CliRun.RedirectedAsync(arguments, connector);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.NotNull(connector.Settings);
        Assert.Equal(simulate, connector.Settings.Simulate);
        Assert.Equal(speed, connector.Settings.Speed);
    }

    [Fact]
    public async Task RunAsync_DurationOption_IsReadInSeconds()
    {
        var connector = new FakeConnector();

        await CliRun.RedirectedAsync("monitor --simulate --duration 0.05", connector);

        Assert.Equal(TimeSpan.FromMilliseconds(50), Assert.IsType<MonitorSettings>(connector.Settings).Duration);
    }

    [Theory]
    [InlineData("monitor", PollingRate.Standard)]
    [InlineData("monitor --high-res", PollingRate.HighResolution)]
    [InlineData("monitor -r", PollingRate.HighResolution)]
    [InlineData("monitor --highest-res", PollingRate.HighestResolution)]
    [InlineData("monitor -R", PollingRate.HighestResolution)]
    [InlineData("monitor -R --simulate --speed 60", PollingRate.HighestResolution)]
    public async Task RunAsync_ResolutionOption_SelectsPollingRate(string arguments, PollingRate expected)
    {
        var connector = new FakeConnector();

        var run = await CliRun.RedirectedAsync($"{arguments} --duration 0.05", connector);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Empty(run.Error);
        Assert.Equal(expected, Assert.IsType<MonitorSettings>(connector.Settings).PollingRate);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task RunAsync_HelpOption_ListsAllCommandsWithoutConnecting(string arguments)
    {
        var connector = new FakeConnector();

        var run = await CliRun.RedirectedAsync(arguments, connector);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Empty(run.Error);
        Assert.All(["info", "slots", "settings", "monitor"], command => Assert.Contains(command, run.Out));
        Assert.Contains("-V, --version", run.Out);
        Assert.DoesNotContain("-v,", run.Out);
        Assert.Contains("None of the commands changes anything on the charger.", run.Out);
        Assert.Null(connector.Settings);
    }

    [Theory]
    [InlineData("--version")]
    [InlineData("-V")]
    public async Task RunAsync_VersionOption_ShowsFullVersionWithoutCommit(string arguments)
    {
        var connector = new FakeConnector();
        var productVersion = FileVersionInfo.GetVersionInfo(typeof(CliApplication).Assembly.Location).ProductVersion;

        var run = await CliRun.RedirectedAsync(arguments, connector);

        var version = run.Out.Trim();
        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", version);
        Assert.NotNull(productVersion);
        Assert.StartsWith(version, productVersion);
        Assert.Null(connector.Settings);
    }

    [Fact]
    public async Task RunAsync_HelpForMonitor_ListsItsOptions()
    {
        var run = await CliRun.RedirectedAsync("monitor --help", new FakeConnector());

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.All(["--simulate", "--speed", "--duration"], option => Assert.Contains(option, run.Out));
        Assert.DoesNotContain("--version", run.Out);
    }

    [Fact]
    public async Task RunAsync_HelpForMonitor_ExplainsPollingRates()
    {
        var run = await CliRun.RedirectedAsync("monitor --help", new FakeConnector());

        // The output wraps at the width of the console, so spaces and line breaks are treated alike.
        var help = string.Join(' ', run.Out.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(
            $"-r, --high-res Poll every {PollingRate.HighResolution.Interval.TotalMilliseconds} ms instead of every "
            + $"{PollingRate.Standard.Interval.TotalMilliseconds} ms.",
            help);
        Assert.Contains(
            $"-R, --highest-res Poll every {PollingRate.HighestResolution.Interval.TotalMilliseconds} ms. Not recommended: ", help);
    }

    #endregion
}
