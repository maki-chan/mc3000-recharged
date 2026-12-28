using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.Connection;

internal interface IChargerConnector
{
    #region Properties

    /// <summary>Has no default, so that a simulated charger is never shown as a real one by mistake.</summary>
    bool IsSimulated { get; }

    /// <summary>What the connection allows. Has no default, so that nobody can write to a real charger by mistake.</summary>
    TransportAccess Access { get; }

    /// <summary>How many seconds pass at the charger per real second. Only a simulated charger may differ from 1.</summary>
    double Speed => 1;

    #endregion

    #region Public Methods

    /// <exception cref="ChargerException">No charger can be used.</exception>
    Task<Mc3000Client> ConnectAsync(CancellationToken cancellationToken);

    #endregion
}
