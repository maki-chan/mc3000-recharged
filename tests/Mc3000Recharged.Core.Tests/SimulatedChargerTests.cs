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
        await client.StartAllAsync();

        charger.Advance(TimeSpan.FromMinutes(10));
        var early = await client.ReadLiveAsync(0);
        charger.Advance(TimeSpan.FromMinutes(30));
        var later = await client.ReadLiveAsync(0);
        charger.Advance(TimeSpan.FromHours(4));
        var end = await client.ReadLiveAsync(0);

        Assert.Equal(SlotStatus.Charge, early.Status);
        Assert.Equal(1000, early.CurrentMa);
        Assert.InRange(early.CapacityMah, 166, 167);
        Assert.True(later.VoltageMv > early.VoltageMv);
        Assert.Equal(SlotStatus.Finished, end.Status);
        Assert.Equal(0, end.CurrentMa);
        Assert.InRange(end.VoltageMv, 4180, 4200);
        Assert.InRange(end.CapacityMah, 1550, 1650);
    }

    [Fact]
    public async Task Advance_DischargeMode_StopsAtCutoffVoltage()
    {
        var charger = Create(
            new SimulatedBattery(BatteryType.LiIon, 2000, 1),
            TestData.VectorSettings with { Mode = ChargeMode.Discharge, CutTimeMinutes = 0 });
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync();

        charger.Advance(TimeSpan.FromMinutes(30));
        var early = await client.ReadLiveAsync(0);
        charger.Advance(TimeSpan.FromHours(5));
        var end = await client.ReadLiveAsync(0);

        Assert.Equal(SlotStatus.Discharge, early.Status);
        Assert.Equal(500, early.CurrentMa);
        Assert.Equal(SlotStatus.Finished, end.Status);
        Assert.InRange(end.VoltageMv, 3000, 3100);
        Assert.InRange(end.CapacityMah, 1900, 2050);
    }

    [Fact]
    public async Task Advance_NickelBattery_StopsAtDeltaPeak()
    {
        var charger = Create(new SimulatedBattery(BatteryType.NiMh, 2000, 0.8), SimulatedCharger.CreateSettings(BatteryType.NiMh));
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync();

        charger.Advance(TimeSpan.FromHours(2));
        var end = await client.ReadLiveAsync(0);

        Assert.Equal(SlotStatus.Finished, end.Status);
        Assert.InRange(end.CapacityMah, 400, 430);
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
        await client.StartAllAsync();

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

        Assert.Equal(
            [
                (SlotStatus.Discharge, 1), (SlotStatus.Rest, 1), (SlotStatus.Charge, 1), (SlotStatus.Rest, 1),
                (SlotStatus.Discharge, 2), (SlotStatus.Rest, 2), (SlotStatus.Charge, 2), (SlotStatus.Finished, 2),
            ],
            seen);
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
        await client.StartAllAsync();

        charger.Advance(TimeSpan.FromHours(5));
        var end = await client.ReadLiveAsync(0);

        Assert.Equal(SlotStatus.Finished, end.Status);
        Assert.InRange(end.VoltageMv, 3780, 3820);
    }

    [Fact]
    public async Task Advance_TimeLimitReached_StopsProgram()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1), TestData.VectorSettings with { CutTimeMinutes = 30 });
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync();

        charger.Advance(TimeSpan.FromHours(1));

        Assert.Equal(SlotStatus.TimeLimit, (await client.ReadLiveAsync(0)).Status);
    }

    [Fact]
    public async Task ReadLiveAsync_HigherSpeed_AcceleratesSimulation()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1), speed: 60);
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync();

        _time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(TimeSpan.FromMinutes(10), (await client.ReadLiveAsync(0)).Elapsed);
    }

    [Theory]
    [InlineData(SlotStatus.InputVoltageLow)]
    [InlineData(SlotStatus.BatteryTooHot)]
    [InlineData(SlotStatus.ReversePolarity)]
    public async Task SetError_RunningSlot_StopsUntilErrorIsCleared(SlotStatus error)
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1));
        await using var client = await ConnectAsync(charger);
        await client.StartAllAsync();

        charger.SetError(0, error);
        var failed = await client.ReadLiveAsync(0);
        await client.StartAllAsync();
        var stillFailed = await client.ReadLiveAsync(0);
        charger.ClearError(0);
        await client.StartAllAsync();

        Assert.Equal(error, failed.Status);
        Assert.Equal(0, failed.CurrentMa);
        Assert.Equal(error, stillFailed.Status);
        Assert.Equal(SlotStatus.Charge, (await client.ReadLiveAsync(0)).Status);
    }

    [Fact]
    public async Task StartAllAndStopAll_EmptySlots_AffectOnlyOccupiedSlots()
    {
        var charger = Create(new SimulatedBattery(BatteryType.LiIon, 3000, 0.1));
        await using var client = await ConnectAsync(charger);

        await client.StartAllAsync();
        Assert.Equal(SlotStatus.Charge, (await client.ReadLiveAsync(0)).Status);
        Assert.Equal(SlotStatus.Standby, (await client.ReadLiveAsync(1)).Status);

        await client.StopAllAsync();
        Assert.Equal(SlotStatus.Standby, (await client.ReadLiveAsync(0)).Status);
    }

    [Fact]
    public async Task CreateDemo_DefaultOptions_RunsAllSlots()
    {
        await using var client = await Mc3000Client.ConnectAsync(SimulatedCharger.CreateDemo());

        for (var slot = 0; slot < 4; slot++)
        {
            Assert.True((await client.ReadLiveAsync(slot)).Status.IsWorking);
        }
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
