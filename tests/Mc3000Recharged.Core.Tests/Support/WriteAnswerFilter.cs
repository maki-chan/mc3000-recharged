using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.Core.Tests.Support;

/// <summary>Passes everything on except the acknowledgement of write requests.</summary>
internal sealed class WriteAnswerFilter(SimulatedCharger inner) : TransportDecorator(inner)
{
    #region Public Methods

    public override async ValueTask<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var response = await base.ReceiveAsync(cancellationToken);

            if (response[0] != Frame.WriteAcknowledge)
            {
                return response;
            }
        }
    }

    #endregion
}
