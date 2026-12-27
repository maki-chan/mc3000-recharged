using System.Reflection;
using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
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

    /// <summary>Separates the version from the commit it was built from.</summary>
    private const char CommitSeparator = '+';

    #endregion

    #region Properties

    /// <summary>The full version from the Git tag, for example 0.2.0-beta.1, but without the commit.</summary>
    internal static string Version { get; } = typeof(CliApplication).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split(CommitSeparator)[0] ?? "unknown";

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
            output.WriteRawLine(Version);

            return ExitCode.Success;
        }

        var app = new CommandApp();
        app.Configure(config =>
        {
            config.SetApplicationName("mc3000");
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
        output.WriteErrorHint("Run 'mc3000 --help' to see all commands and options.");

        return ExitCode.InvalidArguments;
    }

    #endregion
}
