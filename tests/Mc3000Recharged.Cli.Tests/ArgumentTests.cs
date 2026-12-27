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

        run.ExitCode.Should().Be(ExitCode.InvalidArguments);
        run.Out.Should().BeEmpty();
        run.Error.Should().StartWith("Error: ").And.Contain(message);
        connector.Settings.Should().BeNull();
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

        speed.ExitCode.Should().Be(ExitCode.InvalidArguments);
        speed.Error.Should().StartWith("Error: --speed needs a positive number up to 100000.");
        duration.ExitCode.Should().Be(ExitCode.InvalidArguments);
        duration.Error.Should().StartWith("Error: --duration needs a positive number up to 100000.");
        connector.Settings.Should().BeNull();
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

        run.ExitCode.Should().Be(ExitCode.Success);
        connector.Settings.Should().NotBeNull();
        connector.Settings.Simulate.Should().Be(simulate);
        connector.Settings.Speed.Should().Be(speed);
    }

    [Fact]
    public async Task RunAsync_DurationOption_IsReadInSeconds()
    {
        var connector = new FakeConnector();

        await CliRun.RedirectedAsync("monitor --simulate --duration 0.05", connector);

        connector.Settings.Should().BeOfType<MonitorSettings>().Which.Duration.Should().Be(TimeSpan.FromMilliseconds(50));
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

        run.ExitCode.Should().Be(ExitCode.Success);
        run.Error.Should().BeEmpty();
        connector.Settings.Should().BeOfType<MonitorSettings>().Which.PollingRate.Should().Be(expected);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task RunAsync_HelpOption_ListsAllCommandsWithoutConnecting(string arguments)
    {
        var connector = new FakeConnector();

        var run = await CliRun.RedirectedAsync(arguments, connector);

        run.ExitCode.Should().Be(ExitCode.Success);
        run.Error.Should().BeEmpty();
        run.Out.Should().ContainAll("info", "slots", "settings", "monitor");
        run.Out.Should().Contain("-V, --version").And.NotContain("-v,");
        run.Out.Should().Contain("None of the commands changes anything on the charger.");
        connector.Settings.Should().BeNull();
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

        run.ExitCode.Should().Be(ExitCode.Success);
        version.Should().MatchRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$");
        productVersion.Should().NotBeNull().And.StartWith(version);
        connector.Settings.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_HelpForMonitor_ListsItsOptions()
    {
        var run = await CliRun.RedirectedAsync("monitor --help", new FakeConnector());

        run.ExitCode.Should().Be(ExitCode.Success);
        run.Out.Should().ContainAll("--simulate", "--speed", "--duration").And.NotContain("--version");
    }

    [Fact]
    public async Task RunAsync_HelpForMonitor_ExplainsPollingRates()
    {
        var run = await CliRun.RedirectedAsync("monitor --help", new FakeConnector());

        // The output wraps at the width of the console, so spaces and line breaks are treated alike.
        var help = string.Join(' ', run.Out.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        help.Should().Contain(
            $"-r, --high-res Poll every {PollingRate.HighResolution.Interval.TotalMilliseconds} ms instead of every "
            + $"{PollingRate.Standard.Interval.TotalMilliseconds} ms.");
        help.Should().Contain(
            $"-R, --highest-res Poll every {PollingRate.HighestResolution.Interval.TotalMilliseconds} ms. Not recommended: ");
    }

    #endregion
}
