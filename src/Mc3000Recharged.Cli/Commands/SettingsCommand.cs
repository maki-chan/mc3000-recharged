using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Cli.Commands;

internal sealed class SettingsCommand(IChargerConnector connector, CliOutput output) : ClientCommand<ConnectionSettings>(connector)
{
    #region Protected Methods

    private protected override async Task RunAsync(Mc3000Client client, ConnectionSettings settings, CancellationToken cancellationToken)
    {
        var reports = new List<SlotSettingsReport>();

        for (var slot = 0; slot < Mc3000Client.SlotCount; slot++)
        {
            reports.Add(await client.ReadSettingsAsync(slot, cancellationToken));
        }

        output.Out.Write(SettingsTable.Create(reports, output.TableBorder));
    }

    #endregion
}
