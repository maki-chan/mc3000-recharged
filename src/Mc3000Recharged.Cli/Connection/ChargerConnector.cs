using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.Cli.Connection;

/// <summary>Opens a USB charger or a simulated one. This is the only place where the program connects.</summary>
internal sealed class ChargerConnector : IChargerConnector
{
    #region Constants

    // Read-only: this program cannot change settings or start and stop slots, not even by mistake.
    private const TransportAccess Access = TransportAccess.ReadOnly;

    #endregion

    #region Public Methods

    public Task<Mc3000Client> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        return settings.Simulate
            ? ConnectSimulatorAsync(settings.Speed, cancellationToken)
            : ConnectUsbAsync(cancellationToken);
    }

    #endregion

    #region Private Methods

    private static Task<Mc3000Client> ConnectSimulatorAsync(double speed, CancellationToken cancellationToken)
    {
        var charger = SimulatedCharger.CreateDemo(new SimulatedChargerOptions { Speed = speed, Access = Access });

        return Mc3000Client.ConnectAsync(charger, cancellationToken: cancellationToken);
    }

    private static async Task<Mc3000Client> ConnectUsbAsync(CancellationToken cancellationToken)
    {
        ChargerException? lastError = null;

        foreach (var device in HidChargerTransport.FindCandidates())
        {
            try
            {
                return await Mc3000Client.ConnectAsync(
                    HidChargerTransport.Open(device, Access), cancellationToken: cancellationToken);
            }
            catch (ChargerException exception)
            {
                lastError = exception;
            }
        }

        throw lastError ?? new ChargerException("No MC3000 found. Is it connected by USB and switched on?");
    }

    #endregion
}
