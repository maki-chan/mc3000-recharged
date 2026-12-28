using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

/// <summary>The behavior after a battery was taken out is from recordings of a real charger with firmware 1.27.</summary>
public sealed class AbortTrackerTests
{
    #region Fields

    private static readonly LiveData Running = new() { Status = SlotStatus.Discharge, IsLedOn = true };
    private static readonly LiveData Broken = new() { Status = SlotStatus.BatteryBreak };
    private static readonly LiveData Empty = new() { Status = SlotStatus.Standby };
    private static readonly LiveData Standby = Empty with { IsLedOn = true };
    private static readonly LiveData Finished = new() { Status = SlotStatus.Finished, IsLedOn = true };

    private readonly AbortTracker _tracker = new();
    private int _seconds;

    #endregion

    #region Public Methods

    [Fact]
    public void Add_Error_StaysInStandbyWithItsFirstTime()
    {
        Add(Running, Broken, Broken, Empty, Empty, Standby);

        _tracker.Last.Should().Be(new SlotAbort(At(1), SlotStatus.BatteryBreak));
    }

    [Theory]
    [InlineData(128)]
    [InlineData(135)]
    [InlineData(200)]
    public void Add_AnyErrorWithoutRunningBefore_IsRemembered(byte code)
    {
        Add(Standby, new LiveData { Status = (SlotStatus)code }, Standby);

        _tracker.Last.Should().Be(new SlotAbort(At(1), (SlotStatus)code));
    }

    [Fact]
    public void Add_OtherErrorAfterwards_ReplacesTheFirstOne()
    {
        Add(Running, Broken, Empty, new LiveData { Status = SlotStatus.CheckVoltage }, Standby);

        _tracker.Last.Should().Be(new SlotAbort(At(3), SlotStatus.CheckVoltage));
    }

    [Fact]
    public void Add_RunningAgain_ForgetsTheError()
    {
        Add(Running, Broken, Empty, Standby, Running);

        _tracker.Last.Should().BeNull();
    }

    [Fact]
    public void Add_ErrorMissed_IsRecognizedByTheMissingBattery()
    {
        Add(Running, Empty);
        var afterFirst = _tracker.Last;
        Add(Empty);

        afterFirst.Should().BeNull();
        _tracker.Last.Should().Be(new SlotAbort(At(1), SlotStatus.BatteryBreak));
    }

    [Fact]
    public void Add_StoppedOrFinishedBeforeBatteryIsTakenOut_IsNoError()
    {
        Add(Running, Standby, Empty, Empty);
        var afterStop = _tracker.Last;
        Add(Running, Finished, Empty, Empty);

        afterStop.Should().BeNull();
        _tracker.Last.Should().BeNull();
    }

    [Fact]
    public void Add_LedOffOnlyOnce_IsNoError()
    {
        Add(Running, Empty, Standby, Empty, Empty);

        _tracker.Last.Should().BeNull();
    }

    [Fact]
    public void Interrupt_EmptyAfterwards_IsNoError()
    {
        Add(Running);
        _tracker.Interrupt();
        Add(Empty, Empty);

        _tracker.Last.Should().BeNull();
    }

    [Fact]
    public void Interrupt_ErrorBefore_KeepsTheError()
    {
        Add(Running, Broken);
        _tracker.Interrupt();
        Add(Broken, Empty);

        _tracker.Last.Should().Be(new SlotAbort(At(1), SlotStatus.BatteryBreak));
    }

    [Fact]
    public void Dismiss_SameErrorStillReported_StaysHidden()
    {
        Add(Running, Broken);
        _tracker.Dismiss();
        Add(Broken, Empty, Empty);

        _tracker.Last.Should().BeNull();
    }

    #endregion

    #region Private Methods

    private static DateTimeOffset At(int seconds) => DateTimeOffset.UnixEpoch.AddSeconds(seconds);

    /// <summary>One reading per second.</summary>
    private void Add(params LiveData[] readings)
    {
        foreach (var data in readings)
        {
            _tracker.Add(At(_seconds++), data);
        }
    }

    #endregion
}
