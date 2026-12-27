using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>The result of one run of the command line program.</summary>
internal sealed record CliRun(int ExitCode, string Out, string Error)
{
    #region Fields

    /// <summary>Far more than any run needs, even on a slow computer.</summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    #endregion

    #region Internal Methods

    internal static Task<CliRun> RedirectedAsync(string arguments, IChargerConnector connector)
    {
        return RunAsync(arguments, connector, Redirected);
    }

    internal static Task<CliRun> OnTerminalWithNoColorAsync(string arguments, IChargerConnector connector)
    {
        return RunAsync(arguments, connector, TerminalWithNoColor);
    }

    internal static Task<CliRun> OnColorTerminalAsync(string arguments, IChargerConnector connector)
    {
        return RunAsync(arguments, connector, ColorTerminal);
    }

    /// <summary>
    /// Runs a command that does not end by itself. It is stopped as soon as the output is as expected, so the result
    /// does not depend on the speed of the computer.
    /// </summary>
    /// <param name="arguments">The command line.</param>
    /// <param name="connector">Connects to the simulated charger.</param>
    /// <param name="createConsole">One of the consoles of this class.</param>
    /// <param name="isExpected">Checks the output so far.</param>
    /// <param name="stop">Ends the command. If omitted, it is cancelled, as with Ctrl+C.</param>
    internal static async Task<CliRun> UntilAsync(
        string arguments,
        IChargerConnector connector,
        Func<TextWriter, IAnsiConsole> createConsole,
        Func<string, bool> isExpected,
        Action? stop = null)
    {
        using var cancellation = new CancellationTokenSource();
        var cancellationToken = cancellation.Token;
        var expected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Started on another thread, because monitoring never waits if the output is slower than the polling. The writer
        // belongs to the run, which may still use it if this method gives up waiting.
        var running = Task.Run(async () =>
        {
            await using var output = new WatchedWriter(isExpected, expected);

            return await RunAsync(arguments, connector, createConsole, output, cancellationToken);
        });
        await Task.WhenAny(running, expected.Task, Task.Delay(Timeout));

        if (stop is null)
        {
            await cancellation.CancelAsync();
        }
        else
        {
            stop();
        }

        var run = await running.WaitAsync(Timeout);
        expected.Task.IsCompleted.Should().BeTrue("the output should be as expected, but it was:\n{0}\n{1}", run.Out, run.Error);

        return run;
    }

    internal static IAnsiConsole Redirected(TextWriter writer) => CliOutput.CreateConsole(new AnsiConsoleOutput(writer), null);

    internal static IAnsiConsole TerminalWithNoColor(TextWriter writer)
    {
        return CliOutput.CreateConsole(new FakeTerminal(writer), "1", AnsiSupport.Yes);
    }

    /// <summary>Forces colors, because the tests themselves may run without a terminal.</summary>
    internal static IAnsiConsole ColorTerminal(TextWriter writer)
    {
        return AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new FakeTerminal(writer),
            Ansi = AnsiSupport.Yes,
            ColorSystem = ColorSystemSupport.Standard,
        });
    }

    #endregion

    #region Private Methods

    private static async Task<CliRun> RunAsync(
        string arguments, IChargerConnector connector, Func<TextWriter, IAnsiConsole> createConsole)
    {
        await using var output = new StringWriter();

        return await RunAsync(arguments, connector, createConsole, output, CancellationToken.None);
    }

    private static async Task<CliRun> RunAsync(
        string arguments,
        IChargerConnector connector,
        Func<TextWriter, IAnsiConsole> createConsole,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        await using var error = new StringWriter();
        var exitCode = await CliApplication.RunAsync(
            arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            new CliOutput(createConsole(output), createConsole(error)),
            connector,
            cancellationToken);

        return new CliRun(exitCode, output.ToString() ?? "", error.ToString());
    }

    #endregion
}
