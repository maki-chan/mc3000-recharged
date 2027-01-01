using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Exceptions;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Recordings;

/// <summary>
/// Records every program of every slot by itself. It only reads from the charger. Everything has to be called on the thread of the user
/// interface, but the file is written by another one, so that nothing ever waits for the drive.
/// </summary>
internal sealed class Recorder
{
    #region Constants

    /// <summary>
    /// How often the settings of a slot are read for one recording if the charger does not answer. Each attempt delays the live values.
    /// </summary>
    private const int MaximumAttempts = 5;

    /// <summary>More than 6 hours at the standard polling rate, in case that the drive is full or not there for a while.</summary>
    private const int MaximumPending = 100_000;

    #endregion

    #region Fields

    private readonly ChargerMonitor _monitor;
    private readonly PresetService _presets;
    private readonly Localizer _localizer;
    private readonly RecordingStore _store;
    private readonly Func<bool> _canReadSettings;
    private readonly SlotRecorder[] _slots;

    /// <summary>The recording for which the settings of each slot were last read, and how often.</summary>
    private readonly (long Id, int Count)[] _attempts;

    /// <summary>Held while the changes are saved, so that nothing is lost if the app is closed at the same moment.</summary>
    private readonly Lock _saveSync = new();

    private readonly Lock _pendingSync = new();

    /// <summary>The changes that are not saved yet. Needs the lock, because another thread takes them.</summary>
    private List<RecordingUpdate> _pending = [];

    /// <summary>What the user has changed and is not saved yet, by the number of the recording. Needs the same lock.</summary>
    private Dictionary<long, RecordingRemark> _pendingRemarks = [];

    /// <summary>The latest state of all recordings in the file, and of those that are not saved yet.</summary>
    private readonly SortedDictionary<long, Recording> _recordings = [];

    /// <summary>What has happened before the file could be opened. Only then, the numbers and the unfinished recordings are known.</summary>
    private readonly Queue<Action> _waiting = [];

    private long _nextId;
    private bool _isOpen;

    /// <summary>False if the file is unusable, or after the end.</summary>
    private bool _isWaiting = true;

    private bool _isReadingSettings;

    #endregion

    #region Events

    internal event EventHandler? ProblemChanged;

    /// <summary>Raised if the file was opened, or if recordings were deleted.</summary>
    internal event EventHandler? RecordingsChanged;

    /// <summary>Raised if there is a new recording, or if one has changed. That happens with every reading of a running slot.</summary>
    internal event EventHandler<RecordingUpdate>? RecordingUpdated;

    #endregion

    #region Properties

    /// <summary>Null as long as everything can be saved.</summary>
    internal RecordingProblem? Problem
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                ProblemChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>The slots whose programs are being recorded at the moment.</summary>
    internal IReadOnlyList<int> RecordedSlots => _isOpen && _monitor.State == ConnectionState.Connected
        ? [.. Enumerable.Range(0, _slots.Length).Where(slot => _slots[slot].Active is not null)]
        : [];

    /// <summary>All recordings, from the oldest to the latest one. Empty until the file is open.</summary>
    internal IReadOnlyCollection<Recording> Recordings => _recordings.Values;

    /// <summary>True as soon as the recordings are known.</summary>
    internal bool IsLoaded { get; private set; }

    /// <summary>False if nothing can be saved or deleted, because the file is not open or has become unusable.</summary>
    internal bool CanChange => _isOpen;

    /// <summary>The time between two transactions, and so the most that is lost if the app crashes. Only tests set it.</summary>
    internal TimeSpan SaveInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>The time between two attempts to open the file. Only tests set it.</summary>
    internal TimeSpan RetryInterval { get; set; } = TimeSpan.FromSeconds(10);

    #endregion

    #region Constructors

    /// <param name="monitor">Supplies the readings.</param>
    /// <param name="presets">Supply the names for the recordings.</param>
    /// <param name="localizer">Decides on the order of several names.</param>
    /// <param name="store">Is opened by <see cref="RunAsync"/>.</param>
    /// <param name="canReadSettings">Returns false while the charger is busy, for example after a start.</param>
    internal Recorder(
        ChargerMonitor monitor, PresetService presets, Localizer localizer, RecordingStore store, Func<bool> canReadSettings)
    {
        _monitor = monitor;
        _presets = presets;
        _localizer = localizer;
        _store = store;
        _canReadSettings = canReadSettings;
        _slots = [.. Enumerable.Range(0, Mc3000Client.SlotCount).Select(slot => new SlotRecorder(slot, () => _nextId++))];
        _attempts = new (long, int)[_slots.Length];

        monitor.ReadingReceived += (_, reading) => OnReadingReceived(reading);
        monitor.SettingsReceived += (_, e) => OnSettingsReceived(e.Slot, e.Settings);
        monitor.StateChanged += (_, _) => Interrupt();
    }

    #endregion

    #region Internal Methods

    /// <summary>Records until it is cancelled, or until the file turns out to be unusable.</summary>
    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!await TryOpenAsync())
            {
                if (Problem is { IsTemporary: false })
                {
                    StopWaiting();

                    return;
                }

                await Task.Delay(RetryInterval, cancellationToken);
            }

            while (_isOpen)
            {
                await Task.Delay(SaveInterval, cancellationToken);
                await SaveAsync();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The normal way to stop.
        }
    }

    /// <summary>Decides whether recordings may be deleted automatically.</summary>
    internal void SetKept(IEnumerable<long> ids, bool isKept) => Change(ids, recording => recording with { IsKept = isKept });

    internal void SetNote(IEnumerable<long> ids, string note) => Change(ids, recording => recording with { Note = note });

    /// <summary>Deletes recordings for good. Those that have not ended stay. Returns false if nothing could be deleted.</summary>
    internal async Task<bool> DeleteAsync(IEnumerable<long> ids)
    {
        long[] finished = [.. ids.Where(id => _recordings.TryGetValue(id, out var recording) && !recording.IsUnfinished)];

        try
        {
            await Task.Run(() => Delete(finished));
        }
        catch (RecordingException)
        {
            return false;
        }

        foreach (var id in finished)
        {
            _recordings.Remove(id);
        }

        RecordingsChanged?.Invoke(this, EventArgs.Empty);

        return true;
    }

    /// <summary>Returns all readings of a recording until now, also those that are not saved yet.</summary>
    /// <exception cref="RecordingException">The file cannot be read.</exception>
    internal Task<IReadOnlyList<RecordedReading>> LoadReadingsAsync(long id) => Task.Run(() => LoadReadings(id));

    /// <summary>
    /// Saves the last changes and closes the file. This waits for the drive, because the app would otherwise end before. Recordings of
    /// running slots stay open, and go on after the next start if the slots still run the same programs then.
    /// </summary>
    internal void Close()
    {
        try
        {
            if (_waiting.Count > 0)
            {
                // The last chance for these values. Another program may have closed the file in the meantime.
                Begin(Open());
            }

            if (_isOpen)
            {
                SavePending();
            }
        }
        catch (RecordingException)
        {
            // There is nobody left who could be told about it.
        }

        _isOpen = false;
        StopWaiting();
        _store.Dispose();
    }

    #endregion

    #region Private Methods

    private async Task<bool> TryOpenAsync()
    {
        try
        {
            Begin(await Task.Run(Open));
            Problem = null;

            return true;
        }
        catch (RecordingException exception)
        {
            Problem = exception.Problem;

            return false;
        }
    }

    /// <exception cref="RecordingException">The file cannot be used.</exception>
    private (IReadOnlyList<Recording> Recordings, long NextId) Open()
    {
        _store.Open();

        return (_store.Load(), _store.GetNextId());
    }

    /// <summary>Goes on with the unfinished recordings, and catches up on everything that has happened since the start.</summary>
    private void Begin((IReadOnlyList<Recording> Recordings, long NextId) content)
    {
        // The app was closed while the file was being opened.
        if (!_isWaiting)
        {
            return;
        }

        _nextId = content.NextId;

        foreach (var recording in content.Recordings)
        {
            _recordings[recording.Id] = recording;
        }

        IsLoaded = true;
        RecordingsChanged?.Invoke(this, EventArgs.Empty);
        Resume([.. content.Recordings.Where(recording => recording.End == RecordingEnd.None)]);
        _isOpen = true;

        while (_waiting.TryDequeue(out var action))
        {
            action();
        }

        StopWaiting();
    }

    private void StopWaiting()
    {
        _isWaiting = false;
        _waiting.Clear();
    }

    /// <summary>Does it at once if the file is open, or as soon as it is.</summary>
    private void Record(Action action)
    {
        if (_isOpen)
        {
            action();
        }
        else if (_isWaiting)
        {
            _waiting.Enqueue(action);

            // If it takes too long, the oldest values are lost.
            if (_waiting.Count > MaximumPending)
            {
                _waiting.Dequeue();
            }
        }
    }

    /// <param name="recordings">The recordings that had not ended when the app was closed, from the oldest to the latest one.</param>
    private void Resume(IReadOnlyList<Recording> recordings)
    {
        foreach (var group in recordings.GroupBy(recording => recording.Slot))
        {
            var latest = group.Last();

            // There is only one for each slot, unless someone has changed the file.
            AddPending([.. group.SkipLast(1).Select(recording => new RecordingUpdate(recording with { End = RecordingEnd.ConnectionLost }))]);

            if (latest.Slot >= 0 && latest.Slot < _slots.Length)
            {
                _slots[latest.Slot].Resume(latest);
            }
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            await Task.Run(SavePending);
            Problem = null;
        }
        catch (RecordingException exception)
        {
            if (_isOpen)
            {
                _isOpen = exception.Problem.IsTemporary;
                Problem = exception.Problem;
            }
        }
    }

    /// <exception cref="RecordingException">Nothing was saved. The next attempt includes the same changes.</exception>
    private void SavePending()
    {
        lock (_saveSync)
        {
            List<RecordingUpdate> updates;
            Dictionary<long, RecordingRemark> remarks;

            lock (_pendingSync)
            {
                (updates, remarks) = (_pending, _pendingRemarks);
                (_pending, _pendingRemarks) = ([], []);
            }

            if (updates.Count == 0 && remarks.Count == 0)
            {
                return;
            }

            try
            {
                _store.Save(updates, remarks.Values);
            }
            catch (RecordingException)
            {
                lock (_pendingSync)
                {
                    // If it takes too long, the oldest values are lost.
                    _pending.InsertRange(0, updates);
                    _pending.RemoveRange(0, Math.Max(0, _pending.Count - MaximumPending));

                    foreach (var (id, remark) in remarks)
                    {
                        // The user may have changed it again in the meantime.
                        _pendingRemarks.TryAdd(id, remark);
                    }
                }

                throw;
            }
        }
    }

    private void AddPending(IReadOnlyList<RecordingUpdate> updates)
    {
        lock (_pendingSync)
        {
            _pending.AddRange(updates);
        }

        foreach (var update in updates)
        {
            // The slots do not know what the user has added.
            var recording = _recordings.TryGetValue(update.Recording.Id, out var known)
                ? update.Recording with { IsKept = known.IsKept, Note = known.Note }
                : update.Recording;
            _recordings[recording.Id] = recording;
            RecordingUpdated?.Invoke(this, update with { Recording = recording });
        }
    }

    /// <summary>Changes what belongs to the user. It is saved together with the next readings.</summary>
    private void Change(IEnumerable<long> ids, Func<Recording, Recording> change)
    {
        foreach (var id in ids)
        {
            if (!_isOpen || !_recordings.TryGetValue(id, out var old) || change(old) is var recording && recording == old)
            {
                continue;
            }

            _recordings[id] = recording;

            lock (_pendingSync)
            {
                _pendingRemarks[id] = new RecordingRemark(id, recording.IsKept, recording.Note);
            }

            RecordingUpdated?.Invoke(this, new RecordingUpdate(recording));
        }
    }

    /// <exception cref="RecordingException">Nothing was deleted.</exception>
    private void Delete(IReadOnlyList<long> ids)
    {
        // Otherwise, a change that is just being saved could bring a recording back.
        lock (_saveSync)
        {
            _store.Delete(ids);

            lock (_pendingSync)
            {
                _pending.RemoveAll(update => ids.Contains(update.Recording.Id));

                foreach (var id in ids)
                {
                    _pendingRemarks.Remove(id);
                }
            }
        }
    }

    /// <exception cref="RecordingException">The file cannot be read.</exception>
    private IReadOnlyList<RecordedReading> LoadReadings(long id)
    {
        // Otherwise, readings that are just being saved would be missing in both.
        lock (_saveSync)
        {
            var saved = _store.LoadReadings(id);

            lock (_pendingSync)
            {
                return [.. saved, .. _pending.Where(update => update.Recording.Id == id).Select(update => update.Reading).OfType<RecordedReading>()];
            }
        }
    }

    private void OnReadingReceived(SlotReading reading)
    {
        Record(() => Add(reading));

        if (_isOpen && reading.Data is not null)
        {
            ReadSettingsAsync(reading.Slot).EndAppOnError();
        }
    }

    private void Add(SlotReading reading)
    {
        var slot = _slots[reading.Slot];

        if (reading.Data is { } data)
        {
            AddPending(slot.Add(reading.Timestamp, data));
        }
        else
        {
            slot.Miss();
        }
    }

    private void OnSettingsReceived(int slot, SlotSettings? settings)
    {
        if (settings is null || !(_isOpen || _isWaiting))
        {
            return;
        }

        // The presets could change until the file is open.
        var presetName = _presets.FindNames(settings, _localizer.Culture);
        Record(() =>
        {
            if (_slots[slot].Describe(settings, presetName) is { } update)
            {
                AddPending([update]);
            }
        });
    }

    /// <summary>
    /// Reads the settings of a slot once for each recording, because the live data only contain a small part of them. They do not count as
    /// seen by the user.
    /// </summary>
    private async Task ReadSettingsAsync(int slot)
    {
        if (_slots[slot].Active is not { Settings: null } recording || _isReadingSettings || !_canReadSettings())
        {
            return;
        }

        var count = _attempts[slot].Id == recording.Id ? _attempts[slot].Count : 0;

        if (count >= MaximumAttempts)
        {
            return;
        }

        _attempts[slot] = (recording.Id, count + 1);
        _isReadingSettings = true;

        try
        {
            // The result arrives with the event, like the settings that other parts of the app have read.
            await _monitor.ReadSettingsAsync(slot);
        }
        catch (ChargerException)
        {
            // The next reading tries it again.
        }
        finally
        {
            _isReadingSettings = false;
        }
    }

    private void Interrupt()
    {
        Record(() =>
        {
            foreach (var slot in _slots)
            {
                slot.Interrupt();
            }
        });
    }

    #endregion
}
