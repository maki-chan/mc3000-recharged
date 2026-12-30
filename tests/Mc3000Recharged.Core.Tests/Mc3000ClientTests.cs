using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Protocol.Layouts;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;
using Microsoft.Extensions.Time.Testing;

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

        client.IsConnected.Should().BeTrue();
        client.DeviceInfo.Firmware.Should().Be(new Version(1, 25));
    }

    [Fact]
    public async Task ConnectAsync_OtherDevice_IsRefusedAndReleased()
    {
        var charger = new SimulatedCharger(new SimulatedChargerOptions { DeviceType = "100084" });

        var act = () => Mc3000Client.ConnectAsync(charger);

        await act.Should().ThrowExactlyAsync<UnsupportedDeviceException>();
        charger.IsConnected.Should().BeFalse();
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
        var changedSlot = await client.ReadSettingsAsync(2);
        var otherSlot = await client.ReadSettingsAsync(1);

        stored.Should().Be(wanted);
        changedSlot.Settings.Should().Be(wanted);
        charger.WriteCount.Should().Be(1);
        otherSlot.Settings.Should().NotBe(wanted);
    }

    [Fact]
    public async Task UpdateSettingsAsync_UnchangedSettings_WritesNothing()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);

        await client.UpdateSettingsAsync(0, settings => settings);

        charger.WriteCount.Should().Be(0);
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
        var charger = new SimulatedCharger();
        charger.Insert(0, null, SimulatedCharger.CreateSettings(type));

        await AssertRejectedAsync(new SimulatedCharger(), _ => SimulatedCharger.CreateSettings(type));
        await AssertRejectedAsync(charger, _ => TestData.VectorSettings, $"Slot 1 is set to {type}, which is not supported yet.");
    }

    [Fact]
    public async Task StartAllAsync_SettingsNotAllowed_StartsNothing()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        await client.StopAllAsync();
        charger.Insert(1, null, TestData.VectorSettings with { ChargeCutoffMv = 4300 });
        charger.Insert(3, null, SimulatedCharger.CreateSettings(BatteryType.Ram));

        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        var rejection = await act.Should().ThrowExactlyAsync<StartRejectedException>();
        rejection.Which.Reason.Should().Be(StartRejectionReason.SettingsNotAllowed);
        rejection.Which.Slots.Should().Equal(1, 3);
        rejection.Which.Message.Should().Contain("Slot 2: Charge cutoff 4300 mV is outside 4000-4250 mV.").And.Contain("Slot 4: ");
        (await client.ReadLiveAsync(0)).Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task StartAllAsync_MissingAnswer_StartsNothing()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);
        await client.StopAllAsync();
        charger.DropNextResponses(1);

        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        await act.Should().ThrowExactlyAsync<ChargerTimeoutException>();
        (await client.ReadLiveAsync(0)).Status.Should().Be(SlotStatus.Standby);
    }

    [Theory]
    [InlineData((byte)ChargerCommand.ReadLive)]
    [InlineData((byte)ChargerCommand.ReadSettings)]
    public async Task StartAllAsync_DamagedAnswerOfLastSlot_StartsNothing(byte command)
    {
        var charger = new SimulatedCharger();
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        var transport = new AnswerInterceptor(charger, response =>
        {
            if (response[ResponseLayout.Command] == command && response[ResponseLayout.Slot] == 3)
            {
                response[ResponseLayout.Checksum] ^= 1;
            }
        });
        await using var client = await Mc3000Client.ConnectAsync(transport);

        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        await act.Should().ThrowExactlyAsync<ProtocolException>();
        (await client.ReadLiveAsync(0)).Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task StartAllAsync_SlotWithError_SendsNothing()
    {
        var charger = new SimulatedCharger();
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        charger.Insert(1, null, SimulatedCharger.CreateSettings(BatteryType.Ram));
        charger.SetError(2, SlotStatus.CheckVoltage);
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        var rejection = await act.Should().ThrowExactlyAsync<StartRejectedException>();
        rejection.Which.Reason.Should().Be(StartRejectionReason.SlotError);
        rejection.Which.Slots.Should().Equal(2);
        rejection.Which.Message.Should().Be("No slot was started: Slot 3 reports the error CheckVoltage.");
        (await client.ReadLiveAsync(0)).Status.Should().Be(SlotStatus.Standby);

        // The simulated charger would have cleared the error, just like the real one.
        (await client.ReadLiveAsync(2)).Status.Should().Be(SlotStatus.CheckVoltage);
    }

    [Fact]
    public async Task StartAllAsync_SettingsReplacedAtCharger_StartsNothing()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        await client.StopAllAsync();
        var expected = await ReadAllSettingsAsync(client);
        charger.Insert(2, new SimulatedBattery(BatteryType.Eneloop, 1900, 0.3), SimulatedCharger.CreateSettings(BatteryType.LiIon));

        var act = client.Awaiting(x => x.StartAllAsync(expected));

        var rejection = await act.Should().ThrowExactlyAsync<StartRejectedException>();
        rejection.Which.Reason.Should().Be(StartRejectionReason.SettingsChanged);
        rejection.Which.Slots.Should().Equal(2);
        rejection.Which.Message.Should().Be("No slot was started: Slot 3 has other settings than expected.");
        (await client.ReadLiveAsync(0)).Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task StartAllAsync_AllSlotsEmpty_SendsNothing()
    {
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());

        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        var rejection = await act.Should().ThrowExactlyAsync<StartRejectedException>();
        rejection.Which.Reason.Should().Be(StartRejectionReason.NoBattery);
        rejection.Which.Slots.Should().Equal(0, 1, 2, 3);
    }

    [Fact]
    public async Task StartAllAsync_OtherSlotsRunningOrEmpty_OnlyStartsIfOneIsReady()
    {
        var charger = SimulatedCharger.CreateDemo();
        charger.Insert(1, null);
        await using var client = await Mc3000Client.ConnectAsync(charger);
        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        var rejection = await act.Should().ThrowExactlyAsync<StartRejectedException>();
        charger.Insert(1, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await act.Should().NotThrowAsync();
        var slots = await ReadInParallelAsync(client, 4);

        rejection.Which.Reason.Should().Be(StartRejectionReason.AlreadyRunning);
        rejection.Which.Slots.Should().Equal(0, 2, 3);
        slots.Select(data => data.Status.IsWorking).Should().Equal(true, true, true, true);
    }

    [Fact]
    public async Task StartAllAsync_NothingExpected_StartsAllSlots()
    {
        await using var client = await Mc3000Client.ConnectAsync(SimulatedCharger.CreateDemo());
        await client.StopAllAsync();

        await client.StartAllAsync(TestData.NothingExpected);
        var slots = await ReadInParallelAsync(client, 4);

        slots.Select(data => data.Status.IsWorking).Should().Equal(true, true, true, true);
    }

    [Fact]
    public async Task StartAllAsync_ExpectedSettings_StartsAllSlots()
    {
        await using var client = await Mc3000Client.ConnectAsync(SimulatedCharger.CreateDemo());
        await client.StopAllAsync();
        var expected = await ReadAllSettingsAsync(client);

        await client.StartAllAsync(expected);
        var slots = await ReadInParallelAsync(client, 4);

        slots.Select(data => data.Status.IsWorking).Should().Equal(true, true, true, true);
    }

    [Fact]
    public async Task StartAllAsync_SettingsOfEmptySlotReplaced_StartsOtherSlots()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        await client.StopAllAsync();
        var expected = await ReadAllSettingsAsync(client);
        charger.Insert(2, null, SimulatedCharger.CreateSettings(BatteryType.LiIon));

        await client.StartAllAsync(expected);
        var slots = await ReadInParallelAsync(client, 4);

        slots.Select(data => data.Status.IsWorking).Should().Equal(true, true, false, true);
    }

    [Fact]
    public async Task StopAllAsync_NothingRunning_SendsNothing()
    {
        var charger = new SimulatedCharger();
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        charger.SetError(1, SlotStatus.CheckVoltage);
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var act = client.Awaiting(x => x.StopAllAsync());

        await act.Should().ThrowExactlyAsync<StopRejectedException>();
        charger.IsSetupMenuOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public async Task StopAllAsync_SlotsNotRunningAfterStart_IsOnlySentForAWhile(int seconds, bool isSent)
    {
        var time = new FakeTimeProvider();
        var charger = new SimulatedCharger();
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        charger.IgnoresStartAndStop = true;
        await using var client = await Mc3000Client.ConnectAsync(charger, new Mc3000ClientOptions { TimeProvider = time });
        await client.StartAllAsync(TestData.NothingExpected);
        charger.IgnoresStartAndStop = false;
        time.Advance(TimeSpan.FromSeconds(seconds));

        var exception = await Record.ExceptionAsync(() => client.StopAllAsync());

        // The setup menu shows that the charger has received the request.
        charger.IsSetupMenuOpen.Should().Be(isSent);
        (exception is StopRejectedException).Should().Be(!isSent);
    }

    [Fact]
    public async Task StopAllAsync_AgainAfterStartAndStop_SendsNothing()
    {
        var charger = new SimulatedCharger();
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);
        await client.StopAllAsync();

        var act = client.Awaiting(x => x.StopAllAsync());

        await act.Should().ThrowExactlyAsync<StopRejectedException>();
        charger.IsSetupMenuOpen.Should().BeFalse();
    }

    [Fact]
    public async Task StartAllAsync_NotAcceptedInTime_SaysThatItIsUncertain()
    {
        var charger = new SimulatedCharger { StartsAndStopsToRefuse = 1 };
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var act = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));

        await act.Should().ThrowExactlyAsync<StartNotConfirmedException>();
    }

    [Fact]
    public async Task StopAllAsync_NotAcceptedInTime_CanBeTriedAgain()
    {
        var charger = SimulatedCharger.CreateDemo();
        charger.StartsAndStopsToRefuse = 1;
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var act = client.Awaiting(x => x.StopAllAsync());

        await act.Should().ThrowExactlyAsync<ChargerTimeoutException>();
        await act.Should().NotThrowAsync();
        (await client.ReadLiveAsync(0)).Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task StopAllAsync_OnlyLastSlotRunning_StopsIt()
    {
        var charger = SimulatedCharger.CreateDemo();
        charger.Insert(0, null);
        charger.Insert(1, null);
        charger.Insert(2, null);
        await using var client = await Mc3000Client.ConnectAsync(charger);
        var before = await client.ReadLiveAsync(3);

        await client.StopAllAsync();
        var after = await client.ReadLiveAsync(3);

        before.Status.IsWorking.Should().BeTrue();
        after.Status.Should().Be(SlotStatus.Standby);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StopAllAsync_MissingOrDamagedAnswer_StopsAnyway(bool isMissing)
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);

        if (isMissing)
        {
            charger.DropNextResponses(1);
        }
        else
        {
            charger.CorruptNextResponse();
        }

        await client.StopAllAsync();
        var slots = await ReadInParallelAsync(client, 4);

        slots.Should().OnlyContain(data => data.Status == SlotStatus.Standby);
        charger.IsSetupMenuOpen.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateSettingsAsync_FahrenheitChosenAfterConnecting_WritesInFahrenheit()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        var before = await client.ReadSettingsAsync(0);
        charger.TemperatureUnit = TemperatureUnit.Fahrenheit;

        var stored = await client.UpdateSettingsAsync(0, settings => settings with { CutTemperature = settings.CutTemperature + 2 });

        stored.Should().Be(before.Settings with { CutTemperature = 115, TemperatureUnit = TemperatureUnit.Fahrenheit });
        charger.WriteCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateSettingsAsync_OtherOrUnknownUnit_WritesNothing()
    {
        var charger = new SimulatedCharger { TemperatureUnit = TemperatureUnit.Fahrenheit };

        await AssertRejectedAsync(charger, _ => TestData.VectorSettings, "The charger is set to °F, but the cut temperature is in °C.");
        await AssertRejectedAsync(
            new SimulatedCharger { TemperatureUnit = (TemperatureUnit)2 },
            settings => settings with { Cycles = 2 },
            "Temperature unit 2 is unknown.");
    }

    [Fact]
    public async Task UpdateSettingsAsync_UnitChangedDirectlyBeforeWriting_IsNoticed()
    {
        var charger = new SimulatedCharger();
        var transport = new AnswerInterceptor(charger, response =>
        {
            // The live data are the last thing that is read before writing.
            if (response[ResponseLayout.Command] == (byte)ChargerCommand.ReadLive)
            {
                charger.TemperatureUnit = TemperatureUnit.Fahrenheit;
            }
        });
        await using var client = await Mc3000Client.ConnectAsync(transport);

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));

        var failure = await act.Should().ThrowExactlyAsync<SettingsNotVerifiedException>();
        (failure.Which.Wanted?.CutTemperature, failure.Which.Wanted?.TemperatureUnit).Should().Be((45, TemperatureUnit.Celsius));
        (failure.Which.Stored?.CutTemperature, failure.Which.Stored?.TemperatureUnit).Should().Be((45, TemperatureUnit.Fahrenheit));
    }

    [Theory]
    [InlineData(TemperatureUnit.Fahrenheit, StartRejectionReason.SettingsChanged)]
    [InlineData((TemperatureUnit)2, StartRejectionReason.SettingsNotAllowed)]
    public async Task StartAllAsync_UnitChangedSinceSettingsWereShown_StartsNothing(TemperatureUnit unit, StartRejectionReason reason)
    {
        var charger = new SimulatedCharger();
        charger.Insert(1, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);
        var expected = await ReadAllSettingsAsync(client);
        charger.TemperatureUnit = unit;

        var act = client.Awaiting(x => x.StartAllAsync(expected));

        (await act.Should().ThrowExactlyAsync<StartRejectedException>()).Which.Reason.Should().Be(reason);
        (await client.ReadLiveAsync(1)).Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task StartAllAsync_Fahrenheit_StartsWithSettingsInFahrenheit()
    {
        var charger = new SimulatedCharger { TemperatureUnit = TemperatureUnit.Fahrenheit };
        charger.Insert(1, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);

        await client.StartAllAsync(await ReadAllSettingsAsync(client));
        var data = await client.ReadLiveAsync(1);

        data.Status.Should().Be(SlotStatus.Charge);
    }

    [Fact]
    public async Task StopAllAsync_UnitOutdated_StopsWithoutReadingIt()
    {
        var time = new FakeTimeProvider();
        var charger = SimulatedCharger.CreateDemo();
        var unitCount = 0;
        var transport = new AnswerInterceptor(
            charger, response => unitCount += response[ResponseLayout.Command] == (byte)ChargerCommand.ReadSystem ? 1 : 0);
        await using var client = await Mc3000Client.ConnectAsync(transport, new Mc3000ClientOptions { TimeProvider = time });
        charger.TemperatureUnit = TemperatureUnit.Fahrenheit;
        time.Advance(TimeSpan.FromMinutes(1));

        await client.StopAllAsync();
        var unitCountAfterStop = unitCount;
        var slots = await ReadInParallelAsync(client, 4);

        slots.Should().OnlyContain(data => data.Status == SlotStatus.Standby);
        unitCountAfterStop.Should().Be(1);
    }

    [Theory]
    [InlineData(-10)]
    [InlineData(0)]
    [InlineData(23)]
    [InlineData(70)]
    public async Task ReadLiveAsync_UnitChanged_IsNoticedAtOnce(int celsius)
    {
        var charger = new SimulatedCharger { AmbientTemperatureC = celsius };

        // The time stands still, so the client never reads the unit only because the last answer is too old.
        await using var client = await Mc3000Client.ConnectAsync(charger, new Mc3000ClientOptions { TimeProvider = new FakeTimeProvider() });
        var readings = new List<LiveData> { await client.ReadLiveAsync(0) };

        foreach (var unit in new[] { TemperatureUnit.Fahrenheit, TemperatureUnit.Celsius })
        {
            charger.TemperatureUnit = unit;
            readings.Add(await client.ReadLiveAsync(0));
        }

        readings.Select(data => data.TemperatureUnit)
            .Should().Equal(TemperatureUnit.Celsius, TemperatureUnit.Fahrenheit, TemperatureUnit.Celsius);
        readings.Should().OnlyContain(data => data.BatteryTemperatureC == celsius && data.ChargerTemperatureC == celsius);
    }

    [Fact]
    public async Task ReadLiveAsync_UnitChangedBeforeFirstReading_IsNoticedAtOnce()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger, new Mc3000ClientOptions { TimeProvider = new FakeTimeProvider() });
        charger.TemperatureUnit = TemperatureUnit.Fahrenheit;

        var data = await client.ReadLiveAsync(0);

        (data.TemperatureUnit, data.BatteryTemperatureC).Should().Be((TemperatureUnit.Fahrenheit, 23));
    }

    [Fact]
    public async Task ReadLiveAsync_TemperatureReallyJumps_ReadsTheUnitOnlyThen()
    {
        var charger = new SimulatedCharger();
        var unitCount = 0;
        var transport = new AnswerInterceptor(
            charger, response => unitCount += response[ResponseLayout.Command] == (byte)ChargerCommand.ReadSystem ? 1 : 0);
        await using var client = await Mc3000Client.ConnectAsync(transport, new Mc3000ClientOptions { TimeProvider = new FakeTimeProvider() });
        await client.ReadLiveAsync(0);
        var counts = new List<int> { unitCount };

        await client.ReadLiveAsync(0);
        counts.Add(unitCount);
        charger.AmbientTemperatureC = 40;
        var warm = await client.ReadLiveAsync(0);
        counts.Add(unitCount);
        await client.ReadLiveAsync(0);
        counts.Add(unitCount);

        (warm.TemperatureUnit, warm.BatteryTemperatureC).Should().Be((TemperatureUnit.Celsius, 40));
        counts.Should().Equal(2, 2, 3, 3);
    }

    [Fact]
    public async Task ReadLiveAsync_UnitChangedAndSettingsRead_UsesNewUnitAtOnce()
    {
        var charger = new SimulatedCharger();
        var unitCount = 0;
        var transport = new AnswerInterceptor(
            charger, response => unitCount += response[ResponseLayout.Command] == (byte)ChargerCommand.ReadSystem ? 1 : 0);
        await using var client = await Mc3000Client.ConnectAsync(transport, new Mc3000ClientOptions { TimeProvider = new FakeTimeProvider() });
        await client.ReadLiveAsync(0);
        charger.TemperatureUnit = TemperatureUnit.Fahrenheit;
        await client.ReadSettingsAsync(0);
        var countBefore = unitCount;

        var data = await client.ReadLiveAsync(0);

        (data.TemperatureUnit, data.BatteryTemperatureC).Should().Be((TemperatureUnit.Fahrenheit, 23));

        // The settings already contain the new unit, so the client does not have to ask for it again.
        unitCount.Should().Be(countBefore);
    }

    [Theory]
    [InlineData(TemperatureUnit.Celsius, 0, 0)]
    [InlineData(TemperatureUnit.Celsius, -4.6, -46)]
    [InlineData(TemperatureUnit.Celsius, -20, -100)]
    [InlineData(TemperatureUnit.Fahrenheit, -4.6, -46)]
    [InlineData(TemperatureUnit.Fahrenheit, -20, -100)]
    public async Task ReadLiveAsync_Frost_ReturnsTemperaturesBelowZero(TemperatureUnit unit, double ambient, int expectedTenths)
    {
        var charger = new SimulatedCharger { TemperatureUnit = unit, AmbientTemperatureC = ambient };
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var occupied = await client.ReadLiveAsync(0);
        var empty = await client.ReadLiveAsync(1);

        new[] { occupied.BatteryTemperatureC, occupied.ChargerTemperatureC, empty.BatteryTemperatureC, empty.ChargerTemperatureC }
            .Should().AllBeEquivalentTo(expectedTenths / 10m);
    }

    [Fact]
    public async Task ReadLiveAsync_UnitNotReadable_ReturnsNoDataUntilItIsKnown()
    {
        var time = new FakeTimeProvider();
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger, new Mc3000ClientOptions { TimeProvider = time });
        charger.TemperatureUnit = TemperatureUnit.Fahrenheit;
        time.Advance(TimeSpan.FromSeconds(1));
        charger.CorruptNextResponse();

        var act = client.Awaiting(x => x.ReadLiveAsync(0));

        await act.Should().ThrowExactlyAsync<ProtocolException>();
        (await act()).BatteryTemperatureC.Should().Be(23);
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
        await AssertRejectedAsync(SimulatedCharger.CreateDemo(), settings => settings with { Cycles = 5 }, "Slot 1 is running a program.");
    }

    [Fact]
    public async Task UpdateSettingsAsync_OnlySettingsReportRunningSlot_WritesNothing()
    {
        await AssertReportedAsRunningAsync(ChargerCommand.ReadSettings, SettingsLayout.IsBusy, 1);
    }

    [Fact]
    public async Task UpdateSettingsAsync_OnlyLiveDataReportRunningSlot_WritesNothing()
    {
        await AssertReportedAsRunningAsync(ChargerCommand.ReadLive, LiveLayout.Status, (byte)SlotStatus.Charge);
    }

    [Fact]
    public async Task UpdateSettingsAsync_CancelledDirectlyBeforeWriting_WritesNothing()
    {
        var cancellation = new CancellationTokenSource();
        var charger = new SimulatedCharger();
        var transport = new AnswerInterceptor(charger, response =>
        {
            // The live data are the last thing that is read before writing.
            if (response[ResponseLayout.Command] == (byte)ChargerCommand.ReadLive)
            {
                cancellation.Cancel();
            }
        });
        await using var client = await Mc3000Client.ConnectAsync(transport);

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }, cancellation.Token));

        await act.Should().ThrowExactlyAsync<OperationCanceledException>();
        charger.WriteCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateSettingsAsync_SlotWithError_WritesSettings()
    {
        var charger = new SimulatedCharger();
        charger.SetError(0, SlotStatus.CheckVoltage);
        await using var client = await Mc3000Client.ConnectAsync(charger);

        await client.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 });

        charger.WriteCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateSettingsAsync_SettingsNotStored_ThrowsSettingsNotVerifiedException()
    {
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger { IgnoresWrites = true });

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));

        var failure = await act.Should().ThrowExactlyAsync<SettingsNotVerifiedException>().WithMessage("Slot 1 reports other settings*");
        (failure.Which.Wanted?.Cycles).Should().Be(2);
        (failure.Which.Stored?.Cycles).Should().Be(1);
    }

    [Fact]
    public async Task StartAllAndStopAll_ReadOnlyAccess_AreRefused()
    {
        var charger = SimulatedCharger.CreateDemo(new SimulatedChargerOptions { Access = TransportAccess.ReadOnly });
        charger.Insert(0, new SimulatedBattery(BatteryType.LiIon, 2000, 0.5));
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var start = client.Awaiting(x => x.StartAllAsync(TestData.NothingExpected));
        var stop = client.Awaiting(x => x.StopAllAsync());

        (await start.Should().ThrowExactlyAsync<CommandNotAllowedException>()).Which.Command.Should().Be(0x05);
        (await stop.Should().ThrowExactlyAsync<CommandNotAllowedException>()).Which.Command.Should().Be(0xFE);
    }

    [Fact]
    public async Task UpdateSettingsAsync_MissingAcknowledgement_ReportsUncertaintyAndDoesNotRepeat()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(new WriteAnswerFilter(charger), Fast);

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));

        var failure = await act.Should().ThrowExactlyAsync<SettingsNotVerifiedException>().WithMessage("*settings of slot 1 were stored*");
        failure.Which.InnerException.Should().BeOfType<ChargerTimeoutException>();
        (failure.Which.Wanted?.Cycles).Should().Be(2);
        failure.Which.Stored.Should().BeNull();
        charger.WriteCount.Should().Be(1);
    }

    [Fact]
    public async Task ReadLiveAsync_MissingAnswer_TimesOutAndRecovers()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);
        charger.DropNextResponses(1);

        var act = client.Awaiting(x => x.ReadLiveAsync(0));

        await act.Should().ThrowExactlyAsync<ChargerTimeoutException>();
        (await act()).Slot.Should().Be(0);
    }

    [Fact]
    public async Task ReadMethods_DamagedAnswer_ThrowProtocolException()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var readLive = client.Awaiting(x => x.ReadLiveAsync(0));
        var readSettings = client.Awaiting(x => x.ReadSettingsAsync(0));

        charger.CorruptNextResponse();
        await readLive.Should().ThrowExactlyAsync<ProtocolException>();
        charger.CorruptNextResponse();
        await readSettings.Should().ThrowExactlyAsync<ProtocolException>();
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

        data.Slot.Should().Be(1);
    }

    [Fact]
    public async Task ReadLiveAsync_LateAnswerToEarlierRequest_IsDropped()
    {
        var charger = new SimulatedCharger();
        await using var client = await Mc3000Client.ConnectAsync(charger);
        await charger.SendAsync(PacketBuilder.ReadLive(0));
        charger.Insert(0, null, SimulatedCharger.CreateSettings(BatteryType.Eneloop));

        var data = await client.ReadLiveAsync(0);

        data.BatteryType.Should().Be(BatteryType.Eneloop);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public async Task SlotMethods_InvalidSlot_ThrowBeforeAnythingIsAwaited(int slot)
    {
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());

        var readLive = client.Invoking<Mc3000Client>(x => _ = x.ReadLiveAsync(slot));
        var readSettings = client.Invoking<Mc3000Client>(x => _ = x.ReadSettingsAsync(slot));
        var updateSettings = client.Invoking<Mc3000Client>(x => _ = x.UpdateSettingsAsync(slot, settings => settings));

        readLive.Should().ThrowExactly<ArgumentOutOfRangeException>();
        readSettings.Should().ThrowExactly<ArgumentOutOfRangeException>();
        updateSettings.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task ReadLiveAsync_ManyCallers_NeverSendsInParallel()
    {
        var transport = new OverlapDetector(new SimulatedCharger());

        // The answers are slightly delayed, which must not lead to timeouts on a slow computer.
        await using var client = await Mc3000Client.ConnectAsync(
            transport, new Mc3000ClientOptions { ResponseTimeout = TimeSpan.FromSeconds(10) });

        var results = await ReadInParallelAsync(client, 100);

        results.Select(data => data.Slot).Should().Equal(Enumerable.Range(0, 100).Select(i => i % 4));
        transport.Overlapped.Should().BeFalse();
    }

    [Fact]
    public async Task MonitorAsync_AllSlots_PollsInTurnWithIncreasingTimestamps()
    {
        await using var client = await Mc3000Client.ConnectAsync(SimulatedCharger.CreateDemo(), Fast);
        var start = DateTimeOffset.UtcNow;

        var readings = await TakeAsync(client, 8);

        readings.Select(reading => reading.Slot).Should().Equal(0, 1, 2, 3, 0, 1, 2, 3);
        readings.Select(reading => reading.Data?.Slot).Should().Equal(0, 1, 2, 3, 0, 1, 2, 3);
        readings.Should().BeInAscendingOrder(reading => reading.Timestamp);
        readings[0].Timestamp.Should().BeOnOrAfter(start).And.BeOnOrBefore(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task MonitorAsync_MissingAnswer_Continues()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);
        charger.DropNextResponses(1);

        var readings = await TakeAsync(client, 3);

        readings[0].Data.Should().BeNull();
        readings[0].Error.Should().BeOfType<ChargerTimeoutException>();
        readings[1].Data.Should().NotBeNull();
        readings[2].Data.Should().NotBeNull();
    }

    [Fact]
    public void PollInterval_DefaultOptions_ReadsEverySlotOncePerSecond()
    {
        var options = new Mc3000ClientOptions();

        (options.PollInterval * Frame.SlotCount).Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task MonitorAsync_ConnectionLost_ReportsItAndEnds()
    {
        var charger = SimulatedCharger.CreateDemo();
        await using var client = await Mc3000Client.ConnectAsync(charger, Fast);
        var notifications = 0;
        client.Disconnected += (_, _) => notifications++;

        var monitor = client.Awaiting(async Task (x) =>
        {
            await foreach (var reading in x.MonitorAsync())
            {
                if (reading.Slot == 2)
                {
                    charger.Disconnect();
                }
            }
        });
        var readAfterwards = client.Awaiting(x => x.ReadSystemAsync());

        await monitor.Should().ThrowExactlyAsync<ChargerDisconnectedException>();
        notifications.Should().Be(1);
        client.IsConnected.Should().BeFalse();
        await readAfterwards.Should().ThrowExactlyAsync<ChargerDisconnectedException>();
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
        var act = () => pending.WaitAsync(TimeSpan.FromSeconds(10));

        await act.Should().ThrowExactlyAsync<ChargerDisconnectedException>();
    }

    [Fact]
    public async Task DisposeAsync_OpenConnection_IsNotReportedAsLost()
    {
        var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());
        var notified = false;
        client.Disconnected += (_, _) => notified = true;

        await client.DisposeAsync();

        notified.Should().BeFalse();
        client.IsConnected.Should().BeFalse();
    }

    #endregion

    #region Private Methods

    /// <param name="charger">The charger, whose first slot is changed.</param>
    /// <param name="change">The change that must be rejected.</param>
    /// <param name="reason">The only reason that is expected, or null if it does not matter.</param>
    private static async Task AssertRejectedAsync(
        SimulatedCharger charger, Func<SlotSettings, SlotSettings> change, string? reason = null)
    {
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, change));

        var rejection = await act.Should().ThrowExactlyAsync<SettingsRejectedException>();
        charger.WriteCount.Should().Be(0);

        if (reason is not null)
        {
            rejection.Which.Reasons.Should().Equal(reason);
        }
    }

    /// <summary>Changes one byte in every answer to a command, so that only this answer says that the slot is running.</summary>
    private static async Task AssertReportedAsRunningAsync(ChargerCommand command, int offset, byte value)
    {
        var charger = new SimulatedCharger();
        var transport = new AnswerInterceptor(charger, response =>
        {
            if (response[ResponseLayout.Command] == (byte)command)
            {
                response[offset] = value;
                response[ResponseLayout.Checksum] = response.AsSpan(..ResponseLayout.Checksum).SumModulo256();
            }
        });
        await using var client = await Mc3000Client.ConnectAsync(transport);

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));

        (await act.Should().ThrowExactlyAsync<SettingsRejectedException>())
            .Which.Reasons.Should().Equal("Slot 1 is running a program.");
        charger.WriteCount.Should().Be(0);
    }

    private static async Task<Dictionary<int, SlotSettings>> ReadAllSettingsAsync(Mc3000Client client)
    {
        var settings = new Dictionary<int, SlotSettings>();

        for (var slot = 0; slot < Mc3000Client.SlotCount; slot++)
        {
            settings.Add(slot, (await client.ReadSettingsAsync(slot)).Settings);
        }

        return settings;
    }

    /// <summary>Sends all requests at once, for the four slots in turn.</summary>
    private static Task<LiveData[]> ReadInParallelAsync(Mc3000Client client, int count)
    {
        return Task.WhenAll(Enumerable.Range(0, count).Select(i => client.ReadLiveAsync(i % 4)));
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
