using System.Collections.Concurrent;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol.Layouts;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>
/// Writes down the command of every request before it reaches the simulated charger, so it also contains the ones that the charger
/// refuses. A test can use it to prove that the app did not send something.
/// </summary>
internal sealed class RecordingTransport(SimulatedCharger inner, ConcurrentQueue<ChargerCommand> commands) : IChargerTransport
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

    public ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
    {
        commands.Enqueue((ChargerCommand)frame.Span[RequestLayout.Command]);

        return inner.SendAsync(frame, cancellationToken);
    }

    public ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default) => inner.ReceiveAsync(cancellationToken);

    public void DiscardPending() => inner.DiscardPending();

    public ValueTask DisposeAsync() => inner.DisposeAsync();

    #endregion
}
