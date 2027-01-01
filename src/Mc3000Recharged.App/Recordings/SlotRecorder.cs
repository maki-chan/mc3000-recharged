using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Recordings;

/// <summary>
/// Finds out when a program of one slot begins and ends. The charger does not report this directly, so the app can only compare the
/// readings, also after it could not read the slot for a while.
/// </summary>
/// <param name="slot">Zero-based slot index.</param>
/// <param name="createId">Returns the number of a new recording.</param>
internal sealed class SlotRecorder(int slot, Func<long> createId)
{
    #region Constants

    /// <summary>The charger sends the program time with 16 bits, so it is not known after more seconds.</summary>
    private const double MaximumElapsedSeconds = ushort.MaxValue;

    /// <summary>After this factor times the usual time between two readings, the app has not watched the slot.</summary>
    private const double MaximumDelay = 5;

    #endregion

    #region Fields

    /// <summary>Between the clock of the computer and the program time of the charger.</summary>
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(10);

    /// <summary>
    /// After a longer time, the app has not watched the slot, for example because the computer was sleeping. A simulated charger can run
    /// faster than the clock, so minutes between two readings may be normal.
    /// </summary>
    private static readonly TimeSpan MinimumGap = TimeSpan.FromSeconds(60);

    private DateTimeOffset? _latestAt;

    /// <summary>The time between the last two readings.</summary>
    private TimeSpan _distance = TimeSpan.Zero;

    /// <summary>True if the slot was not running in the reading before.</summary>
    private bool _wasIdle;

    /// <summary>True if the app has not watched the slot since the last reading.</summary>
    private bool _isInterrupted;

    /// <summary>True if an answer was missing since the last reading.</summary>
    private bool _hasMissedAnswer;

    /// <summary>True if the last reading has said for the first time that the battery is gone.</summary>
    private bool _isBatteryGone;

    #endregion

    #region Properties

    /// <summary>The recording of the running program. Null if there is none.</summary>
    internal Recording? Active { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>Goes on with a recording that had not ended when the app was closed, if the slot still runs the same program.</summary>
    internal void Resume(Recording recording)
    {
        Active = recording;
        Interrupt();
    }

    /// <summary>Called if the app cannot watch the slot for a while. Then, nobody knows what happens to it.</summary>
    internal void Interrupt()
    {
        _isInterrupted = true;
        _wasIdle = false;
        _isBatteryGone = false;
    }

    /// <summary>Called if a single answer is missing.</summary>
    internal void Miss() => _hasMissedAnswer = true;

    internal IReadOnlyList<RecordingUpdate> Add(DateTimeOffset time, LiveData data)
    {
        CheckDistance(time);
        var updates = new List<RecordingUpdate>();

        if (data.Status.IsWorking)
        {
            // An answer is often missing after a start, so the program may be another one than before.
            if ((_isInterrupted || _hasMissedAnswer || !HasSameProgram(data)) && Active is not null && !IsStillRunning(time, data))
            {
                updates.Add(End(_isInterrupted ? RecordingEnd.ConnectionLost : RecordingEnd.Stopped));
            }

            updates.Add(AddReading(Active ?? Start(time, data), time, data));
            _isBatteryGone = false;
        }
        else if (Active is not null)
        {
            CheckEnd(data, updates);
        }

        _wasIdle = !data.Status.IsWorking;
        _isInterrupted = false;
        _hasMissedAnswer = false;

        return updates;
    }

    /// <summary>
    /// Adds what the live data do not contain. Returns null if this is already known or if the settings do not belong to the running
    /// program.
    /// </summary>
    internal RecordingUpdate? Describe(SlotSettings settings, string? presetName)
    {
        if (Active is not { Settings: null } active || (settings.BatteryType, settings.Mode) != (active.BatteryType, active.Mode))
        {
            return null;
        }

        Active = active with { Settings = settings, PresetName = presetName };

        return new RecordingUpdate(Active);
    }

    #endregion

    #region Private Methods

    private void CheckDistance(DateTimeOffset time)
    {
        if (_latestAt is { } latestAt)
        {
            var distance = time - latestAt;

            // The clock of the computer can also be set back.
            if (distance < -Tolerance || (_distance > TimeSpan.Zero && distance > MinimumGap && distance > _distance * MaximumDelay))
            {
                Interrupt();
            }

            _distance = distance;
        }

        _latestAt = time;
    }

    private bool HasSameProgram(LiveData data) => (Active?.BatteryType, Active?.Mode) == (data.BatteryType, data.Mode);

    /// <summary>Returns whether the slot can still run the program of the recording. It cannot if its program began after the last reading.</summary>
    private bool IsStillRunning(DateTimeOffset time, LiveData data)
    {
        if (Active is not { } active || !HasSameProgram(data) || time < active.LastReadingAt)
        {
            return false;
        }

        var hasReachedLimit = (active.Elapsed + (time - active.LastReadingAt)).TotalSeconds >= MaximumElapsedSeconds;

        return hasReachedLimit || time - data.Elapsed <= active.LastReadingAt + Tolerance;
    }

    private Recording Start(DateTimeOffset time, LiveData data)
    {
        var isStartMissing = !_wasIdle && data.Elapsed > Tolerance;
        var startedAt = isStartMissing ? time - data.Elapsed : time;

        // The gap before this program does not belong to it.
        _isInterrupted = false;

        return new Recording(createId(), slot, DateTimeOffset.FromUnixTimeMilliseconds(startedAt.ToUnixTimeMilliseconds()))
        {
            IsStartMissing = isStartMissing,
            BatteryType = data.BatteryType,
            Mode = data.Mode,
        };
    }

    private RecordingUpdate AddReading(Recording recording, DateTimeOffset time, LiveData data)
    {
        // The clock of the computer can go back a little when it is synchronized.
        var latest = time > recording.LastReadingAt ? time : recording.LastReadingAt;
        var timeMs = (long)(latest - recording.StartedAt).TotalMilliseconds;
        var steps = recording.Steps;
        var last = steps.Count > 0 ? steps[^1] : null;
        var step = new RecordedStep(data.Status, data.Cycle, timeMs, data.CapacityMah, data.EnergyMwh);

        steps = last is not null && (last.Status, last.Cycle) == (step.Status, step.Cycle)
            ? [.. steps.SkipLast(1), step with { StartMs = last.StartMs }]
            : [.. steps, step];

        Active = recording with
        {
            LastReadingAt = latest,
            TemperatureUnit = data.TemperatureUnit,
            Elapsed = data.Elapsed,
            ReadingCount = recording.ReadingCount + 1,
            MaximumTemperatureC = Math.Max(recording.MaximumTemperatureC ?? data.BatteryTemperatureC, data.BatteryTemperatureC),
            ResistanceMilliohm = data.InternalResistanceMilliohm ?? recording.ResistanceMilliohm,
            Steps = steps,
        };

        var reading = new RecordedReading
        {
            TimeMs = timeMs,
            Step = steps.Count - 1,
            IsAfterGap = _isInterrupted,
            ElapsedSeconds = (int)data.Elapsed.TotalSeconds,
            VoltageMv = data.VoltageMv,
            CurrentMa = data.CurrentMa,
            CapacityMah = data.CapacityMah,
            EnergyMwh = data.EnergyMwh,
            PowerMw = data.PowerMw,
            BatteryTemperatureC = data.BatteryTemperatureC,
            ChargerTemperatureC = data.ChargerTemperatureC,
            ResistanceMilliohm = data.InternalResistanceMilliohm,
        };

        return new RecordingUpdate(Active, reading);
    }

    /// <summary>Called if the slot of the active recording is not running.</summary>
    private void CheckEnd(LiveData data, List<RecordingUpdate> updates)
    {
        // The program time stands still at the end. In standby, nobody knows whether another program has run in the meantime.
        if (_isInterrupted && (data.Status == SlotStatus.Standby || !HasSameProgram(data) || data.Elapsed < Active?.Elapsed))
        {
            updates.Add(End(RecordingEnd.ConnectionLost));
        }
        else if (data.Status == SlotStatus.Finished)
        {
            if (_isInterrupted)
            {
                TakeFinalValues(data);
            }

            updates.Add(End(RecordingEnd.Finished));
        }
        else if (data.Status.IsError)
        {
            updates.Add(End(RecordingEnd.Error, data.Status));
        }
        else if (!data.IsSlotEmpty)
        {
            updates.Add(End(RecordingEnd.Stopped));
        }
        else if (_isBatteryGone)
        {
            // The error was too short to be seen. This needs two readings, because a poor contact could switch off the LED for a moment.
            updates.Add(End(RecordingEnd.Error, SlotStatus.BatteryBreak));
        }
        else
        {
            _isBatteryGone = true;
        }
    }

    /// <summary>
    /// The slot has finished while the app could not watch it, but the charger still reports the result. With more than one step, nobody
    /// knows to which one the values belong.
    /// </summary>
    private void TakeFinalValues(LiveData data)
    {
        if (Active is { Steps: [var step] } active && data.BatteryType.GetProgram(data.Mode) is SlotProgram.Charge or SlotProgram.Discharge)
        {
            Active = active with
            {
                Elapsed = data.Elapsed,
                Steps = [step with { CapacityMah = data.CapacityMah, EnergyMwh = data.EnergyMwh }],
            };
        }
    }

    private RecordingUpdate End(RecordingEnd end, SlotStatus? error = null)
    {
        var recording = (Active ?? throw new InvalidOperationException("There is no recording.")) with { End = end, Error = error };
        Active = null;
        _isBatteryGone = false;

        return new RecordingUpdate(recording);
    }

    #endregion
}
