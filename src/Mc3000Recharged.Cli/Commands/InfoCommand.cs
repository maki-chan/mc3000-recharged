using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Cli.Commands;

internal sealed class InfoCommand(IChargerConnector connector, CliOutput output) : ClientCommand<ConnectionSettings>(connector)
{
    #region Protected Methods

    private protected override Task RunAsync(Mc3000Client client, ConnectionSettings settings, CancellationToken cancellationToken)
    {
        output.Out.Write(InfoTable.Create(client.DeviceInfo, output.TableBorder));

        if (!client.DeviceInfo.SupportsWriting)
        {
            output.WriteWarning($"Settings can only be written with firmware {SystemInfo.MinimumWriteFirmware} or newer.");
        }

        return Task.CompletedTask;
    }

    #endregion
}
