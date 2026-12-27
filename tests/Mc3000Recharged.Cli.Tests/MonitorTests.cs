using Mc3000Recharged.Cli.Tests.Support;

namespace Mc3000Recharged.Cli.Tests;

public sealed class MonitorTests
{
    #region Constants

    private const string ShowCursor = "\e[?25h";

    #endregion

    #region Fields

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    #endregion

    #region Public Methods

    [Fact]
    public async Task Monitor_WithoutTerminal_WritesOneLinePerReading()
    {
        var run = await CliRun.RedirectedAsync("monitor --duration 0.3", new FakeConnector()).WaitAsync(Timeout);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Empty(run.Error);
        var lines = run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.All(lines, line => Assert.Matches(@"^\d\d:\d\d:\d\d\.\d{3}  Slot [1-4]: ", line));
        Assert.Matches(@"Slot 1: LiIon   Charge     00:00:0\d  3\.7\d\d V  1\.000 A ", lines[0]);
    }

    [Fact]
    public async Task Monitor_OnTerminal_UpdatesTableAndShowsCursorAgain()
    {
        var run = await CliRun.OnColorTerminalAsync("monitor --duration 0.3", new FakeConnector()).WaitAsync(Timeout);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Contains("stop with Ctrl+C", run.Out);
        Assert.Contains("Eneloop", run.Out);
        Assert.Contains(ShowCursor, run.Out);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Monitor_Cancelled_StopsSuccessfully(bool terminal)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var run = await (terminal
            ? CliRun.OnColorTerminalAsync("monitor", new FakeConnector(), cancellation.Token)
            : CliRun.RedirectedAsync("monitor", new FakeConnector(), cancellation.Token)).WaitAsync(Timeout);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.NotEmpty(run.Out);
        Assert.Empty(run.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Monitor_MissingAnswer_WarnsAndContinues(bool terminal)
    {
        var connector = new DroppingConnector(answersToDrop: 3);

        var run = await (terminal
            ? CliRun.OnColorTerminalAsync("monitor --duration 1", connector)
            : CliRun.RedirectedAsync("monitor --duration 1", connector)).WaitAsync(Timeout);

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Contains("Warning: Slot ", run.Out);
        Assert.Contains("LiIon", run.Out);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Monitor_ConnectionLost_ReportsError(bool terminal)
    {
        var connector = new FakeConnector();
        using var unplug = new Timer(_ => connector.Charger.Disconnect(), null, 200, System.Threading.Timeout.Infinite);

        var run = await (terminal
            ? CliRun.OnColorTerminalAsync("monitor", connector)
            : CliRun.RedirectedAsync("monitor", connector)).WaitAsync(Timeout);

        Assert.Equal(ExitCode.ChargerError, run.ExitCode);
        Assert.Contains("Error: ", run.Error);
    }

    #endregion
}
