using Spectre.Console;

namespace Mc3000Recharged.Cli.Output;

/// <summary>
/// Standard output for results and standard error for messages. All texts are written as plain text and never as
/// Spectre markup, so square brackets in them have no special meaning.
/// </summary>
internal sealed class CliOutput(IAnsiConsole output, IAnsiConsole error)
{
    #region Constants

    // Wide enough that nothing is wrapped in files and pipes.
    private const int RedirectedWidth = 200;

    #endregion

    #region Properties

    internal IAnsiConsole Out { get; } = output;

    /// <summary>True if a table can be updated in place.</summary>
    internal bool SupportsLiveDisplay => Out.Profile.Out.IsTerminal && Out.Profile.Capabilities.Ansi;

    /// <summary>Lines are only drawn on a terminal. In files and pipes they would be in the way.</summary>
    internal TableBorder TableBorder => Out.Profile.Out.IsTerminal ? TableBorder.Rounded : TableBorder.None;

    private IAnsiConsole Error { get; } = error;

    #endregion

    #region Internal Methods

    internal static CliOutput ForProcess()
    {
        var noColor = Environment.GetEnvironmentVariable("NO_COLOR");

        return new CliOutput(
            CreateConsole(new AnsiConsoleOutput(Console.Out), noColor),
            CreateConsole(new AnsiConsoleOutput(Console.Error), noColor));
    }

    /// <summary>Creates a console that writes no control sequences to files and pipes or if NO_COLOR is set.</summary>
    /// <param name="output">Where the console writes to.</param>
    /// <param name="noColor">The value of NO_COLOR.</param>
    /// <param name="ansi">Whether the terminal understands control sequences.</param>
    internal static IAnsiConsole CreateConsole(
        IAnsiConsoleOutput output, string? noColor, AnsiSupport ansi = AnsiSupport.Detect)
    {
        var plain = !output.IsTerminal || !string.IsNullOrEmpty(noColor);
        var settings = new AnsiConsoleSettings { Out = output, Ansi = ansi };

        if (plain)
        {
            settings.Ansi = AnsiSupport.No;
            settings.ColorSystem = ColorSystemSupport.NoColors;
            settings.Interactive = InteractionSupport.No;

            // The default enrichers switch colors on again in some build environments.
            settings.Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false };
        }

        var console = AnsiConsole.Create(settings);

        if (!output.IsTerminal)
        {
            console.Profile.Width = RedirectedWidth;
        }

        return console;
    }

    internal void WriteError(string message) => Error.Write(new Text($"Error: {message}\n", Theme.Error));

    internal void WriteWarning(string message) => Error.Write(new Text($"Warning: {message}\n", Theme.Warning));

    /// <summary>Writes an explanation below an error.</summary>
    internal void WriteErrorHint(string message) => Error.Write(new Text($"{message}\n"));

    /// <summary>Writes one line without wrapping or formatting.</summary>
    internal void WriteRawLine(string line) => Out.Profile.Out.Writer.WriteLine(line);

    #endregion
}
