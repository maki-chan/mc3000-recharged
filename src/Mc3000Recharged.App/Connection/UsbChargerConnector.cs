using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.App.Connection;

/// <summary>Connects to the first MC3000 that is found at a USB port.</summary>
internal sealed class UsbChargerConnector : IChargerConnector
{
    #region Properties

    public bool IsSimulated => false;

    /// <summary>
    /// Read-only: the app cannot change settings or start and stop slots, not even by mistake. This has never been tested with a
    /// real charger.
    /// </summary>
    public TransportAccess Access => TransportAccess.ReadOnly;

    #endregion

    #region Public Methods

    public Task<Mc3000Client> ConnectAsync(CancellationToken cancellationToken)
    {
        // Searching and opening USB devices blocks, which must not happen on the thread of the user interface.
        return Task.Run(() => ConnectFirstAsync(cancellationToken), cancellationToken);
    }

    #endregion

    #region Private Methods

    private async Task<Mc3000Client> ConnectFirstAsync(CancellationToken cancellationToken)
    {
        ChargerException? lastError = null;

        foreach (var device in HidChargerTransport.FindCandidates())
        {
            try
            {
                return await Mc3000Client.ConnectAsync(HidChargerTransport.Open(device, Access), cancellationToken: cancellationToken);
            }
            catch (ChargerException exception)
            {
                // Other devices use the same IDs, so the next one may be the charger.
                lastError = exception;
            }
        }

        throw lastError ?? new ChargerException("No MC3000 found.");
    }

    #endregion
}
