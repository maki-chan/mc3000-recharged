using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Core.Client;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>Connects to a simulated charger that leaves some requests unanswered afterwards.</summary>
internal sealed class DroppingConnector(int answersToDrop) : IChargerConnector
{
    #region Fields

    private readonly FakeConnector _inner = new() { ResponseTimeout = TimeSpan.FromMilliseconds(500) };

    #endregion

    #region Public Methods

    public async Task<Mc3000Client> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        var client = await _inner.ConnectAsync(settings, cancellationToken);
        _inner.Charger.DropNextResponses(answersToDrop);

        return client;
    }

    #endregion
}
