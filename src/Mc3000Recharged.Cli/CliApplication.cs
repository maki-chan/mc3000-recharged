using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Mc3000Recharged.Core;
using Mc3000Recharged.Core.Exceptions;
using Spectre.Console.Cli;

namespace Mc3000Recharged.Cli;

/// <summary>Defines the commands and turns every outcome into an exit code.</summary>
internal static class CliApplication
{
    #region Constants

    internal const string VersionOption = "--version";

    /// <summary>A capital letter, so that -v stays free for a possible --verbose.</summary>
    internal const string ShortVersionOption = "-V";

    private const string ProgramName = "mc3000-cli";

    #endregion

    #region Internal Methods

    internal static async Task<int> RunAsync(
        IReadOnlyList<string> args, CliOutput output, IChargerConnector connector, CancellationToken cancellationToken = default)
    {
        if (args.Count == 0)
        {
            return ReportInvalidArguments(output, "No command given.");
        }

        // Spectre has its own version option, but its short form is always -v. It stays off, because no version is set below.
        if (args[0] is VersionOption or ShortVersionOption)
        {
            output.WriteRawLine(ProductVersion.Current);

            return ExitCode.Success;
        }

        var app = new CommandApp();
        app.Configure(config =>
        {
            config.SetApplicationName(ProgramName);
            config.ConfigureConsole(output.Out);
            config.SetHelpProvider(new ReadOnlyHelpProvider(config.Settings));

            // Without strict parsing, a mistyped --simulate would be ignored and a real charger would be used.
            config.UseStrictParsing();
            config.PropagateExceptions();
            config.Settings.Registrar.RegisterInstance(output);
            config.Settings.Registrar.RegisterInstance(connector);

            config.AddCommand<InfoCommand>("info").WithDescription("Show device type, firmware and global settings");
            config.AddCommand<SlotsCommand>("slots").WithDescription("Show the current measurements of all slots");
            config.AddCommand<SettingsCommand>("settings").WithDescription("Show the program of all slots");
            config.AddCommand<MonitorCommand>("monitor")
                .WithDescription("Show measurements continuously, stop with Ctrl+C")
                .WithExample("monitor", "--simulate", "--speed", "60");
        });

        try
        {
            return await app.RunAsync(args, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ExitCode.Success;
        }
        catch (CommandAppException exception)
        {
            return ReportInvalidArguments(output, exception.Message);
        }
        catch (ChargerException exception)
        {
            output.WriteError(exception.Message);

            return ExitCode.ChargerError;
        }
    }

    #endregion

    #region Private Methods

    private static int ReportInvalidArguments(CliOutput output, string message)
    {
        output.WriteError(message);
        output.WriteErrorHint($"Run '{ProgramName} --help' to see all commands and options.");

        return ExitCode.InvalidArguments;
    }

    #endregion
}
