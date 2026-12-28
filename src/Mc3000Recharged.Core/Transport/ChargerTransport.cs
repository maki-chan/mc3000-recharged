using System.Threading.Channels;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Transport;

/// <summary>
/// Common part of all transports. It applies <see cref="CommandGuard"/> to every frame, so a derived transport
/// cannot forget the check. Only this library can derive from it, and <see cref="SendAsync"/> cannot be overridden.
/// </summary>
public abstract class ChargerTransport : IChargerTransport
{
    #region Constants

    /// <summary>Far more than the client ever leaves unread. The oldest reports are dropped first.</summary>
    private const int MaximumPendingResponses = 64;

    /// <summary>Not a unit of the charger, so nothing can be written.</summary>
    private const TemperatureUnit UnknownUnit = (TemperatureUnit)byte.MaxValue;

    #endregion

    #region Fields

    private readonly Channel<byte[]> _responses = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(MaximumPendingResponses) { FullMode = BoundedChannelFullMode.DropOldest });

    private readonly TransportAccess _access;
    private int _closed;

    /// <summary>
    /// The unit in the latest report that names it. It decides what the cut temperature in a write request means, and must not depend
    /// on what the sender believes.
    /// </summary>
    private volatile TemperatureUnit _temperatureUnit = UnknownUnit;

    #endregion

    #region Events

    public event EventHandler? Disconnected;

    #endregion

    #region Properties

    public bool IsConnected => Volatile.Read(ref _closed) == 0;

    #endregion

    #region Constructors

    private protected ChargerTransport(TransportAccess access) => _access = access;

    #endregion

    #region Public Methods

    ValueTask IChargerTransport.SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken)
    {
        return SendAsync(frame, cancellationToken);
    }

    public async ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _responses.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException exception)
        {
            throw new ChargerDisconnectedException(exception.InnerException);
        }
    }

    public void DiscardPending()
    {
        while (_responses.Reader.TryRead(out _))
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        Close(notify: false);
        await DisposeCoreAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    #endregion

    #region Internal Methods

    /// <summary>
    /// Not public, because a frame does not show whether the firmware supports writing or the slot is running.
    /// Everyone outside of this library has to use the client, which checks both.
    /// </summary>
    internal async ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
    {
        // Check and send the same private copy. The caller could change its buffer at any time.
        var copy = frame.ToArray();
        CommandGuard.EnsureAllowed(copy, _access, _temperatureUnit);
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsConnected)
        {
            throw new ChargerDisconnectedException();
        }

        await SendCoreAsync(copy, cancellationToken).ConfigureAwait(false);
    }

    #endregion

    #region Protected Methods

    /// <summary>Sends a frame that has already been checked.</summary>
    private protected abstract ValueTask SendCoreAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken);

    private protected virtual ValueTask DisposeCoreAsync() => ValueTask.CompletedTask;

    /// <summary>Hands a received report to the reader.</summary>
    private protected void Deliver(byte[] frame)
    {
        _temperatureUnit = PacketParser.FindTemperatureUnit(frame) ?? _temperatureUnit;
        _responses.Writer.TryWrite(frame);
    }

    /// <summary>Marks the connection as lost and wakes up everyone who waits for a response.</summary>
    private protected void ReportDisconnected(Exception? reason) => Close(notify: true, reason);

    #endregion

    #region Private Methods

    private void Close(bool notify, Exception? reason = null)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        _responses.Writer.TryComplete(reason);

        if (notify)
        {
            Disconnected?.Invoke(this, EventArgs.Empty);
        }
    }

    #endregion
}
