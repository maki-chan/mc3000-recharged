using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Mc3000Recharged.Core.Tests;

public sealed class SimulatedChargerTests
{
    #region Fields

    private readonly FakeTimeProvider _time = new();

    #endregion

    #region Public Methods

    [Fact]
    public async Task Advance_LithiumBattery_ChargesWithConstantCurrentThenConstantVoltage()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 2000, 0.2));
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        charger.Advance(TimeSpan.FromMinutes(10));
        var early = await client.ReadLiveAsync(0);
        charger.Advance(TimeSpan.FromMinutes(30));
        var later = await client.ReadLiveAsync(0);
        charger.Advance(TimeSpan.FromHours(4));
        var end = await client.ReadLiveAsync(0);

        early.Status.Should().Be(SlotStatus.Charge);
        early.CurrentMa.Should().Be(1000);
        early.CapacityMah.Should().BeInRange(166, 167);
        later.VoltageMv.Should().BeGreaterThan(early.VoltageMv);
        end.Status.Should().Be(SlotStatus.Finished);
        end.CurrentMa.Should().Be(0);
        end.VoltageMv.Should().BeInRange(4180, 4200);
        end.CapacityMah.Should().BeInRange(1550, 1650);
    }

    [Fact]
    public async Task Advance_DischargeMode_StopsAtCutoffVoltage()
    {
        var charger = Create(
            new SimulatedBattery(BatteryType.LiIon, 2000, 1),
            TestData.VectorSettings with { Mode = ChargeMode.Discharge, CutTimeMinutes = 0 });
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        charger.Advance(TimeSpan.FromMinutes(30));
        var early = await client.ReadLiveAsync(0);
        charger.Advance(TimeSpan.FromHours(5));
        var end = await client.ReadLiveAsync(0);

        early.Status.Should().Be(SlotStatus.Discharge);
        early.CurrentMa.Should().Be(500);
        end.Status.Should().Be(SlotStatus.Finished);
        end.VoltageMv.Should().BeInRange(3000, 3100);
        end.CapacityMah.Should().BeInRange(1900, 2050);
    }

    [Fact]
    public async Task Advance_NickelBattery_StopsAtDeltaPeak()
    {
        var charger = Create(new SimulatedBattery(BatteryType.NiMh, 2000, 0.8), SimulatedCharger.CreateSettings(BatteryType.NiMh));
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        charger.Advance(TimeSpan.FromHours(2));
        var end = await client.ReadLiveAsync(0);

        end.Status.Should().Be(SlotStatus.Finished);
        end.CapacityMah.Should().BeInRange(400, 430);
    }

    [Fact]
    public async Task Advance_CycleMode_RestsBetweenStepsAndCountsCycles()
    {
        var settings = SimulatedCharger.CreateSettings(BatteryType.LiIon) with
        {
            Mode = ChargeMode.Cycle,
            CycleMode = CycleMode.DischargeCharge,
            Cycles = 2,
        };
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 1000, 0.5), settings);
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);
        var seen = new List<(SlotStatus Status, int Cycle)>();

        for (var minute = 0; minute < 24 * 60; minute++)
        {
            charger.Advance(TimeSpan.FromMinutes(1));
            var data = await client.ReadLiveAsync(0);

            if (seen.Count == 0 || seen[^1] != (data.Status, data.Cycle))
            {
                seen.Add((data.Status, data.Cycle));
            }
        }

        seen.Should().Equal(
            (SlotStatus.Discharge, 1),
            (SlotStatus.Rest, 1),
            (SlotStatus.Charge, 1),
            (SlotStatus.Rest, 1),
            (SlotStatus.Discharge, 2),
            (SlotStatus.Rest, 2),
            (SlotStatus.Charge, 2),
            (SlotStatus.Finished, 2));
    }

    [Theory]
    [InlineData(0.9)]
    [InlineData(0.05)]
    public async Task Advance_StorageMode_ReachesStorageVoltage(double charge)
    {
        var settings = SimulatedCharger.CreateSettings(BatteryType.LiIon) with
        {
            Mode = ChargeMode.StorageOrBreakIn,
            ChargeCutoffMv = 3800,
        };
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 2000, charge), settings);
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        charger.Advance(TimeSpan.FromHours(5));
        var end = await client.ReadLiveAsync(0);

        end.Status.Should().Be(SlotStatus.Finished);
        end.VoltageMv.Should().BeInRange(3780, 3820);
    }

    [Fact]
    public async Task Advance_TimeLimitReached_StopsProgram()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1), TestData.VectorSettings with { CutTimeMinutes = 30 });
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        charger.Advance(TimeSpan.FromMinutes(30));
        var end = await client.ReadLiveAsync(0);

        end.Status.Should().Be(SlotStatus.TimeLimit);
    }

    [Fact]
    public async Task ReadLiveAsync_HigherSpeed_AcceleratesSimulation()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1), speed: 60);
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        _time.Advance(TimeSpan.FromSeconds(10));
        var data = await client.ReadLiveAsync(0);

        data.Elapsed.Should().Be(TimeSpan.FromMinutes(10));
    }

    [Theory]
    [InlineData(SlotStatus.InputVoltageLow)]
    [InlineData(SlotStatus.BatteryTooHot)]
    [InlineData(SlotStatus.ReversePolarity)]
    public async Task SetError_RunningSlot_NeedsTwoStartRequests(SlotStatus error)
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1));
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        charger.SetError(0, error);
        var failed = await client.ReadLiveAsync(0);

        // Sent directly, because the client refuses to start while there is an error.
        await charger.SendAsync(PacketBuilder.StartAll());
        var cleared = await client.ReadLiveAsync(0);
        await charger.SendAsync(PacketBuilder.StartAll());
        var restarted = await client.ReadLiveAsync(0);

        failed.Status.Should().Be(error);
        failed.CurrentMa.Should().Be(0);
        cleared.Status.Should().Be(SlotStatus.Standby);
        restarted.Status.Should().Be(SlotStatus.Charge);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task SetError_SlotWithOrWithoutBattery_GoesAwayAfterAWhile(int slot)
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1));
        await using var client = await ConnectAsync(charger);
        charger.SetError(slot, SlotStatus.CheckVoltage);

        charger.Advance(TimeSpan.FromSeconds(15));
        var before = await client.ReadLiveAsync(slot);
        charger.Advance(TimeSpan.FromSeconds(1));
        var after = await client.ReadLiveAsync(slot);

        before.Status.Should().Be(SlotStatus.CheckVoltage);
        after.Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task SendAsync_StopWithoutRunningSlot_OpensSetupMenu()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1));
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync(TestData.NothingExpected);

        await charger.SendAsync(PacketBuilder.StopAll());
        var afterFirst = charger.IsSetupMenuOpen;
        await charger.SendAsync(PacketBuilder.StopAll());

        afterFirst.Should().BeFalse();
        charger.IsSetupMenuOpen.Should().BeTrue();
    }

    [Fact]
    public async Task StartAllAndStopAll_EmptySlots_AffectOnlyOccupiedSlots()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1));
        await using var client = await ConnectAsync(charger);

        await client.StartAllAsync(TestData.NothingExpected);
        var started = await client.ReadLiveAsync(0);
        var empty = await client.ReadLiveAsync(1);
        await client.StopAllAsync();
        var stopped = await client.ReadLiveAsync(0);

        started.Status.Should().Be(SlotStatus.Charge);
        empty.Status.Should().Be(SlotStatus.Standby);
        stopped.Status.Should().Be(SlotStatus.Standby);
    }

    [Fact]
    public async Task CreateDemo_DefaultOptions_RunsAllSlots()
    {
        await using var client = await Mc3000Client.ConnectAsync(SimulatedCharger.CreateDemo());

        var slots = await Task.WhenAll(
            client.ReadLiveAsync(0), client.ReadLiveAsync(1), client.ReadLiveAsync(2), client.ReadLiveAsync(3));

        slots.Should().AllSatisfy(data => data.Status.IsWorking.Should().BeTrue());
    }

    #endregion

    #region Private Methods

    private SimulatedCharger Create(SimulatedBattery battery, SlotSettings? settings = null, double speed = 1)
    {
        var charger = new SimulatedCharger(new SimulatedChargerOptions { TimeProvider = _time, Speed = speed });
        charger.Insert(0, battery, settings ?? SimulatedCharger.CreateSettings(battery.Type));

        return charger;
    }

    private Task<Mc3000Client> ConnectAsync(SimulatedCharger charger)
    {
        return Mc3000Client.ConnectAsync(charger, new Mc3000ClientOptions { TimeProvider = _time });
    }

    #endregion
}
