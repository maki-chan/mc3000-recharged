using Mc3000Recharged.App.Connection;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>Connects to a simulated charger that the test can control, unplug and plug in again.</summary>
internal sealed class TestConnector : IChargerConnector
{
    #region Fields

    private SimulatedCharger? _charger;

    #endregion

    #region Properties

    public bool IsSimulated { get; init; } = true;

    /// <summary>The same as in the app: a real charger can only be read, except in the test mode.</summary>
    public TransportAccess Access => IsSimulated ? TransportAccess.ReadWrite : new UsbChargerConnector(AllowsWriting).Access;

    /// <summary>The test mode for a real charger.</summary>
    internal bool AllowsWriting { get; init; }

    internal SimulatedCharger Charger => _charger ??= SimulatedCharger.CreateDemo(new SimulatedChargerOptions { Access = Access });

    internal bool IsPluggedIn { get; set; } = true;

    internal ReadingHolder Readings { get; } = new();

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
            _charger = null;
        }

        return Mc3000Client.ConnectAsync(Charger, new Mc3000ClientOptions { TimeProvider = Readings }, cancellationToken);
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
