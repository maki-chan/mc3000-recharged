using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.Cli.Connection;

internal interface IChargerConnector
{
    #region Public Methods

    /// <summary>Connects to the charger selected on the command line.</summary>
    /// <exception cref="ChargerException">No charger can be used.</exception>
    Task<Mc3000Client> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken);

    #endregion
}
