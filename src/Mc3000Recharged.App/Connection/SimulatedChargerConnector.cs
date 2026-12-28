using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.Connection;

/// <summary>Connects to a new simulated charger whose slots are all running.</summary>
/// <param name="speed">How many simulated seconds pass per real second.</param>
internal sealed class SimulatedChargerConnector(double speed) : IChargerConnector
{
    #region Properties

    public bool IsSimulated => true;

    public TransportAccess Access => TransportAccess.ReadWrite;

    public double Speed => speed;

    #endregion

    #region Public Methods

    public Task<Mc3000Client> ConnectAsync(CancellationToken cancellationToken)
    {
        var charger = SimulatedCharger.CreateDemo(new SimulatedChargerOptions { Speed = speed, Access = Access });

        return Mc3000Client.ConnectAsync(charger, cancellationToken: cancellationToken);
    }

    #endregion
}
