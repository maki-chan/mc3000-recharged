using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.Core.Tests.Support;

internal abstract class TransportDecorator(SimulatedCharger inner) : IChargerTransport
{
    #region Events

    public event EventHandler? Disconnected
    {
        add => inner.Disconnected += value;
        remove => inner.Disconnected -= value;
    }

    #endregion

    #region Properties

    public bool IsConnected => inner.IsConnected;

    #endregion

    #region Public Methods

    public virtual ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
    {
        return inner.SendAsync(frame, cancellationToken);
    }

    public virtual ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default) => inner.ReceiveAsync(cancellationToken);

    public void DiscardPending() => inner.DiscardPending();

    public ValueTask DisposeAsync() => inner.DisposeAsync();

    #endregion
}
