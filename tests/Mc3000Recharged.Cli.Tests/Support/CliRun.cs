using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>The result of one run of the command line program.</summary>
internal sealed record CliRun(int ExitCode, string Out, string Error)
{
    #region Internal Methods

    internal static Task<CliRun> RedirectedAsync(
        string arguments, IChargerConnector connector, CancellationToken cancellationToken = default)
    {
        return RunAsync(arguments, connector, writer => CliOutput.CreateConsole(new AnsiConsoleOutput(writer), null), cancellationToken);
    }

    internal static Task<CliRun> OnTerminalWithNoColorAsync(
        string arguments, IChargerConnector connector, CancellationToken cancellationToken = default)
    {
        return RunAsync(
            arguments,
            connector,
            writer => CliOutput.CreateConsole(new FakeTerminal(writer), "1", AnsiSupport.Yes),
            cancellationToken);
    }

    /// <summary>Forces colors, because the tests themselves may run without a terminal.</summary>
    internal static Task<CliRun> OnColorTerminalAsync(
        string arguments, IChargerConnector connector, CancellationToken cancellationToken = default)
    {
        return RunAsync(
            arguments,
            connector,
            writer => AnsiConsole.Create(new AnsiConsoleSettings
            {
                Out = new FakeTerminal(writer),
                Ansi = AnsiSupport.Yes,
                ColorSystem = ColorSystemSupport.Standard,
            }),
            cancellationToken);
    }

    #endregion

    #region Private Methods

    private static async Task<CliRun> RunAsync(
        string arguments, IChargerConnector connector, Func<TextWriter, IAnsiConsole> createConsole, CancellationToken cancellationToken)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await CliApplication.RunAsync(
            arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            new CliOutput(createConsole(output), createConsole(error)),
            connector,
            cancellationToken);

        return new CliRun(exitCode, output.ToString(), error.ToString());
    }

    #endregion
}
