using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Tests.Support;

namespace Mc3000Recharged.Cli.Tests;

public sealed class ArgumentTests
{
    #region Public Methods

    [Theory]
    [InlineData("", "No command given.")]
    [InlineData("bogus", "bogus")]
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
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task RunAsync_HelpOption_ListsAllCommandsWithoutConnecting(string arguments)
    {
        var connector = new FakeConnector();

        var run = await CliRun.RedirectedAsync(arguments, connector);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Empty(run.Error);
        Assert.All(["info", "slots", "settings", "monitor"], command => Assert.Contains(command, run.Out));
        Assert.Contains("None of the commands changes anything on the charger.", run.Out);
        Assert.Null(connector.Settings);
    }

    [Fact]
    public async Task RunAsync_HelpForMonitor_ListsItsOptions()
    {
        var run = await CliRun.RedirectedAsync("monitor --help", new FakeConnector());

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.All(["--simulate", "--speed", "--duration"], option => Assert.Contains(option, run.Out));
    }

    #endregion
}
