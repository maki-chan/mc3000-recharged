using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.Core.Tests.Support;

/// <summary>Delays every answer and detects requests that are sent before the previous one was answered.</summary>
internal sealed class OverlapDetector(SimulatedCharger inner) : TransportDecorator(inner)
{
    #region Fields

    private int _pending;

    #endregion

    #region Properties

    internal bool Overlapped { get; private set; }

    #endregion

    #region Public Methods

    public override ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
    {
        Overlapped |= Interlocked.Increment(ref _pending) != 1;

        return base.SendAsync(frame, cancellationToken);
    }

    public override async ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        var response = await base.ReceiveAsync(cancellationToken);
        Interlocked.Decrement(ref _pending);

        return response;
    }

    #endregion
}
