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

        Assert.Equal(0, (await client.ReadLiveAsync(0)).Slot);

        // Checked by the transport, which uses the same access level for the simulator and for USB.
        await Assert.ThrowsAsync<CommandNotAllowedException>(() => client.StartAllAsync());
        await Assert.ThrowsAsync<CommandNotAllowedException>(() => client.StopAllAsync());
    }

    [Theory]
    [InlineData(false, false, PollingRate.Standard)]
    [InlineData(true, false, PollingRate.HighResolution)]
    [InlineData(false, true, PollingRate.HighestResolution)]
    public async Task ConnectAsync_MonitorSettings_PassesPollingRateToClient(bool high, bool highest, PollingRate expected)
    {
        var settings = new MonitorSettings { Simulate = true, HighResolution = high, HighestResolution = highest };

        await using var client = await new ChargerConnector().ConnectAsync(settings, CancellationToken.None);

        Assert.Equal(expected, client.Options.PollingRate);
        Assert.Equal(expected.Interval, client.Options.PollInterval);
    }

    #endregion
}
