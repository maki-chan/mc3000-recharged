using Mc3000Recharged.App.Connection;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>Connects to a simulated charger that the test can control.</summary>
internal sealed class TestConnector : IChargerConnector
{
    #region Properties

    internal SimulatedCharger Charger { get; } = SimulatedCharger.CreateDemo();

    #endregion

    #region Public Methods

    public Task<Mc3000Client> ConnectAsync(CancellationToken cancellationToken)
    {
        return Mc3000Client.ConnectAsync(Charger, cancellationToken: cancellationToken);
    }

    #endregion
}
