using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

public sealed class Mc3000ClientTests
{
    #region Fields

    private static readonly Mc3000ClientOptions Fast = new()
    {
        ResponseTimeout = TimeSpan.FromMilliseconds(100),
        PollInterval = TimeSpan.FromMilliseconds(5),
    };

    #endregion

    #region Public Methods

    [Fact]
    public async Task ConnectAsync_SupportedDevice_ReadsDeviceInformation()
    {
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());

        Assert.True(client.IsConnected);
        Assert.Equal(new Version(1, 25), client.DeviceInfo.Firmware);
    }

    [Fact]
    public async Task ConnectAsync_OtherDevice_IsRefusedAndReleased()
    {
        var charger = new SimulatedCharger(new SimulatedChargerOptions { DeviceType = "100084" });

        await Assert.ThrowsAsync<UnsupportedDeviceException>(() => Mc3000Client.ConnectAsync(charger));

        Assert.False(charger.IsConnected);
    }

    [Fact]
    public async Task UpdateSettingsAsync_ValidSettings_WritesAndReadsBack()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        var wanted = SimulatedCharger.CreateSettings(BatteryType.Eneloop) with
        {
            TrickleCurrentMa = 50,
            TrickleTime = TrickleTime.End,
            DischargeRestMinutes = 20,
        };

        var stored = await client.UpdateSettingsAsync(2, _ => wanted);

        Assert.Equal(wanted, stored);
        Assert.Equal(wanted, (await client.ReadSettingsAsync(2)).Settings);
        Assert.Equal(1, charger.WriteCount);
        Assert.NotEqual(wanted, (await client.ReadSettingsAsync(1)).Settings);
    }

    [Fact]
    public async Task UpdateSettingsAsync_UnchangedSettings_WritesNothing()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);

        await client.UpdateSettingsAsync(0, settings => settings);

        Assert.Equal(0, charger.WriteCount);
    }

    [Fact]
    public async Task UpdateSettingsAsync_InvalidSettings_WritesNothing()
    {
        await AssertRejectedAsync(new SimulatedCharger(), settings => settings with { ChargeCutoffMv = 4300 });
    }

    [Theory]
    [InlineData(BatteryType.NiZn)]
    [InlineData(BatteryType.Ram)]
    public async Task UpdateSettingsAsync_UnsupportedBatteryType_WritesNothing(BatteryType type)
    {
        await AssertRejectedAsync(new SimulatedCharger(), _ => SimulatedCharger.CreateSettings(type));

        var charger = new SimulatedCharger();
        charger.Insert(0, null, SimulatedCharger.CreateSettings(type));
        await AssertRejectedAsync(charger, _ => TestData.VectorSettings);
    }

    [Fact]
    public async Task UpdateSettingsAsync_OldFirmware_WritesNothing()
    {
        var charger = new SimulatedCharger(new SimulatedChargerOptions { Firmware = new Version(1, 11) });

        await AssertRejectedAsync(charger, settings => settings with { Cycles = 2 });
    }

    [Fact]
    public async Task UpdateSettingsAsync_RunningSlot_WritesNothing()
    {
        await AssertRejectedAsync(SimulatedCharger.CreateDemo(), settings => settings with { Cycles = 5 });
    }

    [Fact]
    public async Task UpdateSettingsAsync_SlotWithError_WritesSettings()
    {
        var charger = new SimulatedCharger();
        charger.SetError(0, SlotStatus.CheckBattery);
        await using var client = await Mc3000Client.ConnectAsync(charger);

        await client.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 });

        Assert.Equal(1, charger.WriteCount);
    }

    [Fact]
    public async Task UpdateSettingsAsync_SettingsNotStored_ThrowsSettingsNotVerifiedException()
    {
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger { IgnoresWrites = true });

        await Assert.ThrowsAsync<SettingsNotVerifiedException>(
            () => client.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));
    }

    [Fact]
    public async Task UpdateSettingsAsync_MissingAcknowledgement_ReportsUncertaintyAndDoesNotRepeat()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(new WriteAnswerFilter(charger), Fast);

        var exception = await Assert.ThrowsAsync<SettingsNotVerifiedException>(
            () => client.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));

        Assert.IsType<ChargerTimeoutException>(exception.InnerException);
        Assert.Equal(1, charger.WriteCount);
    }

    [Fact]
    public async Task ReadLiveAsync_MissingAnswer_TimesOutAndRecovers()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);

        charger.DropNextResponses(1);
        await Assert.ThrowsAsync<ChargerTimeoutException>(() => client.ReadLiveAsync(0));

        Assert.Equal(0, (await client.ReadLiveAsync(0)).Slot);
    }

    [Fact]
    public async Task ReadMethods_DamagedAnswer_ThrowProtocolException()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);

        charger.CorruptNextResponse();

        await Assert.ThrowsAsync<ProtocolException>(() => client.ReadLiveAsync(0));

        charger.CorruptNextResponse();

        await Assert.ThrowsAsync<ProtocolException>(() => client.ReadSettingsAsync(0));
    }

    [Fact]
    public async Task ReadLiveAsync_OutdatedAnswers_AreDropped()
    {
        var charger = new SimulatedCharger();
        charger.Insert(1, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var otherSlot = new byte[64];
        otherSlot[0] = 0x55;
        otherSlot[63] = 0x55;
        var otherCommand = new byte[64];
        otherCommand[0] = 0x5F;
        otherCommand[1] = 1;
        charger.InjectBeforeNextResponse(otherSlot);
        charger.InjectBeforeNextResponse(otherCommand);
        charger.InjectBeforeNextResponse([]);

        var data = await client.ReadLiveAsync(1);

        Assert.Equal(1, data.Slot);
    }

    [Fact]
    public async Task ReadLiveAsync_ManyCallers_NeverSendsInParallel()
    {
        var transport = new OverlapDetector(new SimulatedCharger());

        // The answers are slightly delayed, which must not lead to timeouts on a slow computer.
        await using var client = await Mc3000Client.ConnectAsync(
            transport, new Mc3000ClientOptions { ResponseTimeout = TimeSpan.FromSeconds(10) });

        var requests = new List<Task<LiveData>>();

        for (var i = 0; i < 100; i++)
        {
            requests.Add(client.ReadLiveAsync(i % 4));
        }

        var results = await Task.WhenAll(requests);

        Assert.Equal(Enumerable.Range(0, 100).Select(i => i % 4), results.Select(data => data.Slot));
        Assert.False(transport.Overlapped);
    }

    [Fact]
    public async Task MonitorAsync_AllSlots_PollsInTurnWithIncreasingTimestamps()
    {
        await using var client = await Mc3000Client.ConnectAsync(SimulatedCharger.CreateDemo(), Fast);
        var start = DateTimeOffset.UtcNow;

        var readings = await TakeAsync(client, 8);

        Assert.Equal([0, 1, 2, 3, 0, 1, 2, 3], readings.Select(reading => reading.Slot));
        Assert.All(readings, reading => Assert.Equal(reading.Slot, reading.Data?.Slot));
        Assert.Equal(readings.OrderBy(reading => reading.Timestamp), readings);
        Assert.InRange(readings[0].Timestamp, start, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task MonitorAsync_MissingAnswer_Continues()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);
        charger.DropNextResponses(1);

        var readings = await TakeAsync(client, 3);

        Assert.Null(readings[0].Data);
        Assert.IsType<ChargerTimeoutException>(readings[0].Error);
        Assert.NotNull(readings[1].Data);
        Assert.NotNull(readings[2].Data);
    }

    [Fact]
    public void PollInterval_DefaultOptions_ReadsEverySlotOncePerSecond()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), new Mc3000ClientOptions().PollInterval * Frame.SlotCount);
    }

    [Fact]
    public async Task MonitorAsync_ConnectionLost_ReportsItAndEnds()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);
        var notifications = 0;
        client.Disconnected += (_, _) => notifications++;

        await Assert.ThrowsAsync<ChargerDisconnectedException>(async () =>
        {
            await foreach (var reading in client.MonitorAsync())
            {
                if (reading.Slot == 2)
                {
                    charger.Disconnect();
                }
            }
        });

        Assert.Equal(1, notifications);
        Assert.False(client.IsConnected);
        await Assert.ThrowsAsync<ChargerDisconnectedException>(() => client.ReadSystemAsync());
    }

    [Fact]
    public async Task ReadLiveAsync_ConnectionLostWhileWaiting_EndsAtOnce()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(
            charger, new Mc3000ClientOptions { ResponseTimeout = TimeSpan.FromMinutes(1) });
        charger.DropNextResponses(1);

        var pending = client.ReadLiveAsync(0);
        charger.Disconnect();

        await Assert.ThrowsAsync<ChargerDisconnectedException>(() => pending.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task DisposeAsync_OpenConnection_IsNotReportedAsLost()
    {
        var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());
        var notified = false;
        client.Disconnected += (_, _) => notified = true;

        await client.DisposeAsync();

        Assert.False(notified);
        Assert.False(client.IsConnected);
    }

    #endregion

    #region Private Methods

    private static async Task AssertRejectedAsync(SimulatedCharger charger, Func<SlotSettings, SlotSettings> change)
    {
        await using var client = await Mc3000Client.ConnectAsync(charger);

        await Assert.ThrowsAsync<SettingsRejectedException>(() => client.UpdateSettingsAsync(0, change));

        Assert.Equal(0, charger.WriteCount);
    }

    private static async Task<List<SlotReading>> TakeAsync(Mc3000Client client, int count)
    {
        var readings = new List<SlotReading>();

        await foreach (var reading in client.MonitorAsync())
        {
            readings.Add(reading);

            if (readings.Count == count)
            {
                break;
            }
        }

        return readings;
    }

    #endregion
}
