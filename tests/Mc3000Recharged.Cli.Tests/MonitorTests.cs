using System.Diagnostics;
using Mc3000Recharged.Cli.Tests.Support;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Tests;

public sealed class MonitorTests
{
    #region Constants

    private const string ShowCursor = "\e[?25h";

    #endregion

    #region Public Methods

    [Fact]
    public async Task Monitor_WithoutTerminal_WritesOneLinePerReading()
    {
        var run = await CliRun.UntilAsync(
            "monitor", new FakeConnector(), CliRun.Redirected, text => ContainsInOrder(text, "Slot 4: ", "Slot 1: "));

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Empty(run.Error);
        var lines = run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.All(lines, line => Assert.Matches(@"^\d\d:\d\d:\d\d\.\d{3}  Slot [1-4]: ", line));
        Assert.Matches(@"Slot 1: LiIon   Charge     00:00:0\d  3\.7\d\d V  1\.000 A ", lines[0]);
    }

    [Fact]
    public async Task Monitor_OnTerminal_UpdatesTableAndShowsCursorAgain()
    {
        var run = await CliRun.UntilAsync(
            "monitor", new FakeConnector(), CliRun.ColorTerminal, text => ContainsInOrder(text, "Eneloop", "stop with Ctrl+C"));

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
        var run = await CliRun.UntilAsync("monitor", new FakeConnector(), Console(terminal), text => text.Contains("LiIon"));

        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.NotEmpty(run.Out);
        Assert.Empty(run.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Monitor_DurationOver_StopsSuccessfully(bool terminal)
    {
        const string arguments = "monitor --duration 0.5";
        var start = Stopwatch.GetTimestamp();

        var run = await (terminal
            ? CliRun.OnColorTerminalAsync(arguments, new FakeConnector())
            : CliRun.RedirectedAsync(arguments, new FakeConnector())).WaitAsync(CliRun.Timeout);

        // What it has shown by then depends on the speed of the computer. Timers can end slightly early.
        Assert.True(Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(0.4));
        Assert.Equal(ExitCode.Success, run.ExitCode);
        Assert.Empty(run.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Monitor_MissingAnswer_WarnsAndContinues(bool terminal)
    {
        var run = await CliRun.UntilAsync(
            "monitor",
            new DroppingConnector(answersToDrop: 3),
            Console(terminal),
            text => ContainsInOrder(text, "Warning: Slot ", "LiIon"));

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

        var run = await CliRun.UntilAsync(
            "monitor", connector, Console(terminal), text => text.Contains("LiIon"), connector.Charger.Disconnect);

        Assert.Equal(ExitCode.ChargerError, run.ExitCode);
        Assert.Contains("Error: ", run.Error);
    }

    #endregion

    #region Private Methods

    private static Func<TextWriter, IAnsiConsole> Console(bool terminal) => terminal ? CliRun.ColorTerminal : CliRun.Redirected;

    private static bool ContainsInOrder(string text, string first, string second)
    {
        var index = text.IndexOf(first, StringComparison.Ordinal);

        return index >= 0 && text.IndexOf(second, index, StringComparison.Ordinal) >= 0;
    }

    #endregion
}
