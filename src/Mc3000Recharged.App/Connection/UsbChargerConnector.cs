using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.App.Connection;

/// <summary>Connects to the first MC3000 that is found at a USB port.</summary>
/// <param name="allowsWriting">True for the test mode, in which the app can change settings.</param>
internal sealed class UsbChargerConnector(bool allowsWriting) : IChargerConnector
{
    #region Properties

    public bool IsSimulated => false;

    /// <summary>
    /// Read-only, unless the user has asked for the test mode. The app can never start or stop slots, not even by mistake, because
    /// this has not been tested with a real charger.
    /// </summary>
    public TransportAccess Access => allowsWriting ? TransportAccess.WriteSettings : TransportAccess.ReadOnly;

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
