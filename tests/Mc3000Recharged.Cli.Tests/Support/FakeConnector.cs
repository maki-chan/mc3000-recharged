using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>Records what the command line asked for. Always connects to a simulated charger, never to USB.</summary>
internal sealed class FakeConnector : IChargerConnector
{
    #region Properties

    internal SimulatedCharger Charger { get; init; } =
        SimulatedCharger.CreateDemo(new SimulatedChargerOptions { Access = TransportAccess.ReadOnly });

    internal ChargerException? Failure { get; init; }

    /// <summary>Long, so that a slow computer does not cause timeouts that a test did not ask for.</summary>
    internal TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromSeconds(10);

    internal ConnectionSettings? Settings { get; private set; }

    #endregion

    #region Public Methods

    public async Task<Mc3000Client> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        Settings = settings;

        if (Failure is not null)
        {
            throw Failure;
        }

        var options = new Mc3000ClientOptions
        {
            PollInterval = TimeSpan.FromMilliseconds(10),
            ResponseTimeout = ResponseTimeout,
        };

        return await Mc3000Client.ConnectAsync(Charger, options, cancellationToken);
    }

    #endregion
}
