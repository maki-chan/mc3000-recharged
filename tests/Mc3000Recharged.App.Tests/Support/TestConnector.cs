using Mc3000Recharged.App.Connection;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>Connects to a simulated charger that the test can control, unplug and plug in again.</summary>
internal sealed class TestConnector : IChargerConnector
{
    #region Properties

    public bool IsSimulated { get; init; } = true;

    internal SimulatedCharger Charger { get; private set; } = SimulatedCharger.CreateDemo();

    internal bool IsPluggedIn { get; set; } = true;

    /// <summary>Number of attempts to connect so far.</summary>
    internal int Attempts { get; private set; }

    #endregion

    #region Public Methods

    public Task<Mc3000Client> ConnectAsync(CancellationToken cancellationToken)
    {
        Attempts++;

        if (!IsPluggedIn)
        {
            throw new ChargerException("No charger.");
        }

        // A closed connection cannot be used again, just like with a real charger.
        if (!Charger.IsConnected)
        {
            Charger = SimulatedCharger.CreateDemo();
        }

        return Mc3000Client.ConnectAsync(Charger, cancellationToken: cancellationToken);
    }

    #endregion

    #region Internal Methods

    internal void Unplug()
    {
        IsPluggedIn = false;
        Charger.Disconnect();
    }

    #endregion
}
