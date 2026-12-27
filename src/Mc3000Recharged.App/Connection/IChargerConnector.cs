using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.Connection;

internal interface IChargerConnector
{
    #region Properties

    /// <summary>How many seconds pass at the charger per real second. Only a simulated charger may differ from 1.</summary>
    double Speed => 1;

    #endregion

    #region Public Methods

    /// <exception cref="ChargerException">No charger can be used.</exception>
    Task<Mc3000Client> ConnectAsync(CancellationToken cancellationToken);

    #endregion
}
