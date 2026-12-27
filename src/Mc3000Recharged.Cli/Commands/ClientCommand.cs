using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Core.Client;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Mc3000Recharged.Cli.Commands;

/// <summary>Base class for commands that need a connection. It is closed again when the command ends.</summary>
internal abstract class ClientCommand<TSettings>(IChargerConnector connector) : AsyncCommand<TSettings>
    where TSettings : ConnectionSettings
{
    #region Public Methods

    public override ValidationResult Validate(CommandContext context, TSettings settings)
    {
        return context.Remaining.Raw.Count > 0 || context.Remaining.Parsed.Count > 0
            ? ValidationResult.Error("Unexpected arguments after '--'.")
            : ValidationResult.Success();
    }

    public sealed override async Task<int> ExecuteAsync(
        CommandContext context, TSettings settings, CancellationToken cancellationToken)
    {
        await using var client = await connector.ConnectAsync(settings, cancellationToken);
        await RunAsync(client, settings, cancellationToken);

        return ExitCode.Success;
    }

    #endregion

    #region Protected Methods

    private protected abstract Task RunAsync(Mc3000Client client, TSettings settings, CancellationToken cancellationToken);

    #endregion
}
