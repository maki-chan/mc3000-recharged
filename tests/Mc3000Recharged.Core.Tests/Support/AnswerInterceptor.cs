using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.Core.Tests.Support;

/// <summary>Hands every answer to a callback, which can change it, before the client gets it.</summary>
internal sealed class AnswerInterceptor(SimulatedCharger inner, Action<byte[]> intercept) : TransportDecorator(inner)
{
    #region Public Methods

    public override async ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        var response = await base.ReceiveAsync(cancellationToken);
        intercept(response);

        return response;
    }

    #endregion
}
