using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

/// <summary>The behavior and most of the values are from recordings of a real charger with firmware 1.27.</summary>
public sealed class VoltageTrackerTests
{
    #region Fields

    private static readonly LiveData Running = new()
    {
        BatteryType = BatteryType.NiMh,
        Status = SlotStatus.Charge,
        Elapsed = TimeSpan.FromSeconds(95),
        VoltageMv = 1441,
        CapacityMah = 12.2m,
        IsLedOn = true,
    };

    private static readonly LiveData Stopped = Running with { Status = SlotStatus.Standby, CapacityMah = 12 };

    #endregion

    #region Public Methods

    [Fact]
    public void Add_Running_IsLive()
    {
        var states = Track(Running, Running);

        states.Should().Equal(VoltageState.Live, VoltageState.Live);
    }

    [Fact]
    public void Add_SlotStopped_IsLastMeasuredUntilNextStart()
    {
        var states = Track(Running, Stopped, Stopped, Running);

        states.Should().Equal(VoltageState.Live, VoltageState.LastMeasured, VoltageState.LastMeasured, VoltageState.Live);
    }

    [Fact]
    public void Add_AllSlotsStopped_IsLiveAsSoonAsVoltageChanges()
    {
        var states = Track(Running, Stopped with { VoltageMv = 1531 }, Stopped with { VoltageMv = 1521 }, Stopped with { VoltageMv = 1521 });

        states.Should().Equal(VoltageState.Live, VoltageState.LastMeasured, VoltageState.Live, VoltageState.Live);
    }

    [Theory]
    [InlineData(BatteryType.NiMh, VoltageState.LastMeasured)]
    [InlineData(BatteryType.NiCd, VoltageState.LastMeasured)]
    [InlineData(BatteryType.Eneloop, VoltageState.LastMeasured)]
    [InlineData(BatteryType.Ram, VoltageState.LastMeasured)]
    [InlineData(BatteryType.LiIon, VoltageState.Live)]
    [InlineData(BatteryType.NiZn, VoltageState.Live)]
    public void Add_SlotStopped_DependsOnBatteryType(BatteryType type, object expected)
    {
        var states = Track(Stopped with { BatteryType = type });

        states.Should().Equal((VoltageState)expected);
    }

    [Fact]
    public void Add_StandbyWithoutProgramBefore_IsLive()
    {
        var states = Track(Stopped with { Elapsed = TimeSpan.Zero, CapacityMah = 0 });

        states.Should().Equal(VoltageState.Live);
    }

    [Fact]
    public void Add_BatteryTypeChanged_DoesNotTakeOtherVoltageForLive()
    {
        var states = Track(Stopped with { BatteryType = BatteryType.LiIon, VoltageMv = 1322 }, Stopped with { VoltageMv = 1336 });

        states.Should().Equal(VoltageState.Live, VoltageState.LastMeasured);
    }

    [Fact]
    public void Add_LedOff_IsEmptyAfterTwoSeconds()
    {
        var off = Stopped with { IsLedOn = false };

        var states = Track(Stopped, off, off, off);

        states.Should().Equal(VoltageState.LastMeasured, VoltageState.LastMeasured, VoltageState.LastMeasured, VoltageState.NoBattery);
    }

    [Fact]
    public void Add_LedOffForMoment_IsNotEmpty()
    {
        var off = Stopped with { IsLedOn = false };

        var states = Track(off, off, Stopped, off, off);

        states.Should().AllBeEquivalentTo(VoltageState.LastMeasured);
    }

    [Fact]
    public void Add_BatteryInsertedAgain_IsUnknownUntilVoltageChanges()
    {
        var off = Stopped with { IsLedOn = false };

        var states = Track(off, off, off, Stopped, Stopped, Stopped with { VoltageMv = 1440 });

        states.Skip(2).Should().Equal(VoltageState.NoBattery, VoltageState.Unknown, VoltageState.Unknown, VoltageState.Live);
    }

    [Fact]
    public void Add_BatteryInsertedWithoutProgramBefore_IsLive()
    {
        var empty = Stopped with { IsLedOn = false, Elapsed = TimeSpan.Zero, CapacityMah = 0, VoltageMv = 0 };

        var states = Track(empty, empty, empty, empty with { IsLedOn = true, VoltageMv = 1305 });

        states.Skip(2).Should().Equal(VoltageState.NoBattery, VoltageState.Live);
    }

    #endregion

    #region Private Methods

    /// <summary>Returns the state after each reading. There is one second between two readings.</summary>
    private static VoltageState[] Track(params LiveData[] readings)
    {
        var tracker = new VoltageTracker();

        return
        [
            .. readings.Select((data, second) =>
            {
                tracker.Add(DateTimeOffset.UnixEpoch.AddSeconds(second), data);

                return tracker.State;
            }),
        ];
    }

    #endregion
}
