using Mc3000Recharged.Cli.Commands;
using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.Cli.Tests;

/// <summary>Tests the real connector, but only with the simulated charger.</summary>
public sealed class ChargerConnectorTests
{
    #region Public Methods

    [Fact]
    public async Task ConnectAsync_SimulatedCharger_CanReadButNotStartOrStop()
    {
        await using var client = await new ChargerConnector().ConnectAsync(
            new ConnectionSettings { Simulate = true }, CancellationToken.None);

        var data = await client.ReadLiveAsync(0);
        var startAll = client.Awaiting(x => x.StartAllAsync());
        var stopAll = client.Awaiting(x => x.StopAllAsync());

        // Checked by the transport, which uses the same access level for the simulator and for USB.
        await startAll.Should().ThrowExactlyAsync<CommandNotAllowedException>();
        await stopAll.Should().ThrowExactlyAsync<CommandNotAllowedException>();
        data.Slot.Should().Be(0);
    }

    [Theory]
    [InlineData(false, false, PollingRate.Standard)]
    [InlineData(true, false, PollingRate.HighResolution)]
    [InlineData(false, true, PollingRate.HighestResolution)]
    public async Task ConnectAsync_MonitorSettings_PassesPollingRateToClient(bool high, bool highest, PollingRate expected)
    {
        var settings = new MonitorSettings { Simulate = true, HighResolution = high, HighestResolution = highest };

        await using var client = await new ChargerConnector().ConnectAsync(settings, CancellationToken.None);

        client.Options.PollingRate.Should().Be(expected);
        client.Options.PollInterval.Should().Be(expected.Interval);
    }

    #endregion
}
