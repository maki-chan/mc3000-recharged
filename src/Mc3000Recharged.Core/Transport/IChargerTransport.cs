using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.Core.Transport;

/// <summary>Exchanges 64-byte reports with a charger. Reports never include the HID report ID.</summary>
internal interface IChargerTransport : IAsyncDisposable
{
    #region Events

    /// <summary>Raised once when the connection is lost, but not when the transport is disposed.</summary>
    event EventHandler? Disconnected;

    #endregion

    #region Properties

    bool IsConnected { get; }

    #endregion

    #region Public Methods

    /// <summary>
    /// Sends a request. The transports of this library check the command, the structure of the frame and, for
    /// write requests, all values against the limits of the battery type. They do <b>not</b> check the firmware
    /// version or whether the slot is running, because a frame does not contain this information. Use
    /// <see cref="Client.Mc3000Client.UpdateSettingsAsync"/>, which does. The settings or the system information must have been
    /// received before a write request, because the limits also depend on the temperature unit of the charger.
    /// </summary>
    /// <exception cref="CommandNotAllowedException">The command is not on the allow list.</exception>
    /// <exception cref="ProtocolException">The frame is malformed.</exception>
    /// <exception cref="SettingsRejectedException">A write request contains a value that is not allowed.</exception>
    /// <exception cref="ChargerDisconnectedException">The connection is gone.</exception>
    ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default);

    /// <exception cref="ChargerDisconnectedException">The connection is gone.</exception>
    ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default);

    /// <summary>Drops all reports that have been received but not read yet.</summary>
    void DiscardPending();

    #endregion
}
