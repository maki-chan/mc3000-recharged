using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Cli.Commands;

internal sealed class SlotsCommand(IChargerConnector connector, CliOutput output) : ClientCommand<ConnectionSettings>(connector)
{
    #region Protected Methods

    private protected override async Task RunAsync(Mc3000Client client, ConnectionSettings settings, CancellationToken cancellationToken)
    {
        var slots = new LiveData?[Mc3000Client.SlotCount];

        for (var slot = 0; slot < slots.Length; slot++)
        {
            slots[slot] = await client.ReadLiveAsync(slot, cancellationToken);
        }

        output.Out.Write(SlotTable.Create(slots, output.TableBorder));
    }

    #endregion
}
