using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests when a recording begins and ends, without a charger and without a file.</summary>
public sealed class SlotRecorderTests
{
    #region Fields

    private static readonly DateTimeOffset Start = new(2026, 12, 26, 18, 4, 0, TimeSpan.Zero);

    private readonly SlotRecorder _recorder;
    private long _nextId = 1;

    #endregion

    #region Constructors

    public SlotRecorderTests() => _recorder = new SlotRecorder(2, () => _nextId++);

    #endregion

    #region Public Methods

    [Fact]
    public void Add_StartedWhileWatching_RecordsFromTheStart()
    {
        Add(0, SlotStatus.Standby, 0);

        var updates = Add(1, SlotStatus.Discharge, 1);

        updates.Should().HaveCount(1);
        var recording = updates[0].Recording;
        (recording.Id, recording.Slot, recording.BatteryType, recording.ReadingCount).Should().Be((1, 2, BatteryType.Eneloop, 1));
        (recording.StartedAt, recording.IsStartMissing).Should().Be((Start.AddSeconds(1), false));
        (updates[0].Reading?.TimeMs).Should().Be(0);
    }

    [Fact]
    public void Add_AlreadyRunning_MarksTheMissingStart()
    {
        var updates = Add(0, SlotStatus.Discharge, 3600);

        updates[0].Recording.IsStartMissing.Should().BeTrue();
        updates[0].Recording.StartedAt.Should().Be(Start.AddHours(-1));
        (updates[0].Reading?.TimeMs).Should().Be(3_600_000);
    }

    [Theory]
    [InlineData(SlotStatus.Finished, RecordingEnd.Finished, null)]
    [InlineData(SlotStatus.Standby, RecordingEnd.Stopped, null)]
    [InlineData(SlotStatus.TimeLimit, RecordingEnd.Error, SlotStatus.TimeLimit)]
    public void Add_NoLongerRunning_EndsWithTheReason(SlotStatus status, object end, SlotStatus? error)
    {
        Add(0, SlotStatus.Discharge, 1);

        var updates = Add(1, status, 2);

        updates.Should().HaveCount(1);
        (updates[0].Recording.End, updates[0].Recording.Error, updates[0].Reading).Should().Be(((RecordingEnd)end, error, null));
        _recorder.Active.Should().BeNull();
        Add(2, status, 2).Should().BeEmpty();
    }

    [Fact]
    public void Add_BatteryGoneInTwoReadings_EndsWithTheMissedError()
    {
        Add(0, SlotStatus.Discharge, 1);

        var first = _recorder.Add(Start.AddSeconds(1), Create(SlotStatus.Standby, 1) with { IsLedOn = false });
        var second = _recorder.Add(Start.AddSeconds(2), Create(SlotStatus.Standby, 1) with { IsLedOn = false });

        first.Should().BeEmpty();
        second.Should().HaveCount(1);
        (second[0].Recording.End, second[0].Recording.Error).Should().Be((RecordingEnd.Error, SlotStatus.BatteryBreak));
    }

    [Fact]
    public void Add_FinishedAndStartedAgain_BeginsAnotherRecording()
    {
        Add(0, SlotStatus.Discharge, 1);
        Add(1, SlotStatus.Finished, 2);

        var updates = Add(2, SlotStatus.Charge, 0);

        updates[0].Recording.Id.Should().Be(2);
    }

    [Fact]
    public void Add_Cycle_DividesOneRecordingIntoSteps()
    {
        Add(0, SlotStatus.Charge, 1, cycle: 1, capacity: 10);
        Add(1, SlotStatus.Charge, 2, cycle: 1, capacity: 20);
        Add(2, SlotStatus.Rest, 3, cycle: 1, capacity: 20);

        // The time may begin again with each step. This has not been checked with a real charger.
        Add(3, SlotStatus.Discharge, 0, cycle: 1, capacity: 1);
        var updates = Add(4, SlotStatus.Discharge, 0, cycle: 2, capacity: 2);

        updates[0].Recording.Id.Should().Be(1);
        updates[0].Recording.Steps.Should().Equal(
            new RecordedStep(SlotStatus.Charge, 1, 0, 20, 0),
            new RecordedStep(SlotStatus.Rest, 1, 2000, 20, 0),
            new RecordedStep(SlotStatus.Discharge, 1, 3000, 1, 0),
            new RecordedStep(SlotStatus.Discharge, 2, 4000, 2, 0));
        (updates[0].Reading?.Step).Should().Be(3);
    }

    [Theory]
    [InlineData(100, 101)]

    // A little earlier or later, because the clocks differ.
    [InlineData(100, 95)]
    [InlineData(100, 105)]
    public void Interrupt_SameProgramAfterwards_GoesOnWithGap(int seconds, int elapsed)
    {
        Add(0, SlotStatus.Discharge, 1);
        _recorder.Interrupt();

        var updates = Add(seconds, SlotStatus.Discharge, elapsed);

        updates.Should().HaveCount(1);
        updates[0].Recording.Id.Should().Be(1);
        (updates[0].Reading?.IsAfterGap).Should().BeTrue();
        (Add(seconds + 1, SlotStatus.Discharge, elapsed + 1)[0].Reading?.IsAfterGap).Should().BeFalse();
    }

    [Fact]
    public void Interrupt_ProgramTimeAtItsLimit_GoesOn()
    {
        Add(0, SlotStatus.Discharge, 65_000);
        _recorder.Interrupt();

        var updates = Add(7200, SlotStatus.Discharge, ushort.MaxValue);

        updates.Should().HaveCount(1);
        updates[0].Recording.Id.Should().Be(1);
    }

    [Theory]

    // Started again after 50 seconds.
    [InlineData(SlotStatus.Discharge, 50, ChargeMode.Discharge)]
    [InlineData(SlotStatus.Charge, 101, ChargeMode.Charge)]
    public void Interrupt_OtherProgramAfterwards_BeginsAnotherRecording(SlotStatus status, int elapsed, ChargeMode mode)
    {
        Add(0, SlotStatus.Discharge, 1);
        _recorder.Interrupt();

        var updates = _recorder.Add(Start.AddSeconds(100), Create(status, elapsed) with { Mode = mode });

        updates.Select(update => (update.Recording.Id, update.Recording.End)).Should().Equal((1, RecordingEnd.ConnectionLost), (2, RecordingEnd.None));
        (updates[1].Recording.IsStartMissing, updates[1].Reading?.IsAfterGap).Should().Be((true, false));
    }

    [Theory]
    [InlineData(SlotStatus.Standby, 50)]

    // Another program with a shorter time has finished.
    [InlineData(SlotStatus.Finished, 20)]
    public void Interrupt_EndIsUnclear_EndsWithLostConnection(SlotStatus status, int elapsed)
    {
        Add(0, SlotStatus.Discharge, 30);
        _recorder.Interrupt();

        var updates = Add(100, status, elapsed);

        updates.Should().HaveCount(1);
        updates[0].Recording.End.Should().Be(RecordingEnd.ConnectionLost);
    }

    [Fact]
    public void Interrupt_FinishedMeanwhile_TakesTheResult()
    {
        Add(0, SlotStatus.Standby, 0);
        Add(5, SlotStatus.Discharge, 5, capacity: 100);
        _recorder.Interrupt();

        var updates = Add(100, SlotStatus.Finished, 80, capacity: 150);

        updates[0].Recording.End.Should().Be(RecordingEnd.Finished);
        updates[0].Recording.Elapsed.Should().Be(TimeSpan.FromSeconds(80));
        updates[0].Recording.Steps.Should().Equal(new RecordedStep(SlotStatus.Discharge, 1, 0, 150, 0));
    }

    [Fact]
    public void Miss_StartedAgainMeanwhile_BeginsAnotherRecording()
    {
        Add(0, SlotStatus.Discharge, 1000);
        _recorder.Miss();

        var updates = Add(20, SlotStatus.Discharge, 5);

        updates.Select(update => (update.Recording.Id, update.Recording.End)).Should().Equal((1, RecordingEnd.Stopped), (2, RecordingEnd.None));
    }

    [Fact]
    public void Miss_SameProgram_GoesOnWithoutGap()
    {
        Add(0, SlotStatus.Discharge, 1);
        _recorder.Miss();

        var updates = Add(2, SlotStatus.Discharge, 3);

        updates.Should().HaveCount(1);
        (updates[0].Recording.Id, updates[0].Reading?.IsAfterGap).Should().Be((1, false));
    }

    [Fact]
    public void Add_ComputerWasSleeping_LeavesGap()
    {
        Add(0, SlotStatus.Discharge, 1);
        Add(1, SlotStatus.Discharge, 2);

        var updates = Add(3600, SlotStatus.Discharge, 3601);

        updates.Should().HaveCount(1);
        (updates[0].Recording.Id, updates[0].Reading?.IsAfterGap).Should().Be((1, true));
    }

    [Fact]
    public void Add_ClockSetBackFar_NeverGoesBackInTime()
    {
        Add(100, SlotStatus.Discharge, 1);

        var little = Add(99, SlotStatus.Discharge, 2);
        var far = Add(0, SlotStatus.Discharge, 3);

        (little[0].Reading?.TimeMs).Should().Be(0);
        far.Select(update => (update.Recording.Id, update.Recording.End)).Should().Equal((1, RecordingEnd.ConnectionLost), (2, RecordingEnd.None));
    }

    [Fact]
    public void Describe_SettingsOfTheProgram_AreTakenOnce()
    {
        var settings = new SlotSettings { BatteryType = BatteryType.Eneloop, Mode = ChargeMode.Discharge, DischargeCurrentMa = 500 };
        var early = _recorder.Describe(settings, "Early");
        Add(0, SlotStatus.Discharge, 1);

        var wrong = _recorder.Describe(settings with { Mode = ChargeMode.Charge }, "Wrong");
        var right = _recorder.Describe(settings, "Eneloop AA");
        var late = _recorder.Describe(settings with { DischargeCurrentMa = 1000 }, "Late");

        (early, wrong, late).Should().Be((null, null, null));
        (right?.Recording.Settings, right?.Recording.PresetName).Should().Be((settings, "Eneloop AA"));
        Add(1, SlotStatus.Discharge, 2)[0].Recording.PresetName.Should().Be("Eneloop AA");
    }

    #endregion

    #region Private Methods

    private static LiveData Create(SlotStatus status, int elapsed)
    {
        return new LiveData
        {
            BatteryType = BatteryType.Eneloop,
            Mode = ChargeMode.Discharge,
            Status = status,
            Cycle = 1,
            Elapsed = TimeSpan.FromSeconds(elapsed),
            IsLedOn = true,
        };
    }

    private IReadOnlyList<RecordingUpdate> Add(int seconds, SlotStatus status, int elapsed, int cycle = 1, decimal capacity = 0)
    {
        return _recorder.Add(Start.AddSeconds(seconds), Create(status, elapsed) with { Cycle = cycle, CapacityMah = capacity });
    }

    #endregion
}
