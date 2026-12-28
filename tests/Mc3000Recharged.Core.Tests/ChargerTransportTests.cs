using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

/// <summary>Checks the common part of all transports with the simulated charger, which is derived from it.</summary>
public sealed class ChargerTransportTests
{
    #region Public Methods

    [Fact]
    public async Task SendAsync_AlreadyCancelled_SendsNothing()
    {
        await using var charger = new SimulatedCharger();
        var frame = PacketBuilder.WriteSettings(0, TestData.VectorSettings);

        // Without the temperature unit, the settings would already be refused for another reason.
        await charger.SendAsync(PacketBuilder.ReadSystem());
        await charger.ReceiveAsync();

        var act = charger.Awaiting(x => x.SendAsync(frame, new CancellationToken(canceled: true)));

        await act.Should().ThrowExactlyAsync<OperationCanceledException>();
        charger.WriteCount.Should().Be(0);
    }

    [Fact]
    public async Task StartAllAndStopAll_ConnectionLost_ThrowChargerDisconnectedException()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        charger.Disconnect();

        var start = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));
        var stop = client.Awaiting(x => x.StopAllAsync());

        // Both read the slots first, which already fails.
        await start.Should().ThrowExactlyAsync<ChargerDisconnectedException>();
        await stop.Should().ThrowExactlyAsync<ChargerDisconnectedException>();
    }

    [Fact]
    public async Task StopAllAsync_DisconnectedDirectlyAfterStart_SaysThatNothingWasSent()
    {
        var charger = new SimulatedCharger();
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);
        charger.Disconnect();

        var act = client.Awaiting(x => x.StopAllAsync());

        // Nothing is read before stopping then, so only sending can reveal that the request never reached the charger.
        await act.Should().ThrowExactlyAsync<ChargerDisconnectedException>();
    }

    [Fact]
    public void Disconnected_ConnectionLostTwice_IsRaisedOnce()
    {
        var charger = new SimulatedCharger();
        var notifications = 0;
        charger.Disconnected += (_, _) => notifications++;

        charger.Disconnect();
        charger.Disconnect();

        notifications.Should().Be(1);
    }

    [Fact]
    public async Task Disconnected_TransportDisposed_IsNotRaised()
    {
        var charger = new SimulatedCharger();
        var notified = false;
        charger.Disconnected += (_, _) => notified = true;

        await charger.DisposeAsync();

        notified.Should().BeFalse();
        charger.IsConnected.Should().BeFalse();
    }

    #endregion
}
