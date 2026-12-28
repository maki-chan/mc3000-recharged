using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// Remembers the last error of a slot, because the charger soon reports standby again: after about a second if a battery was taken
/// out. At the standard polling rate, each slot is only read once per second, so this error can be missed completely.
/// </summary>
internal sealed class AbortTracker
{
    #region Fields

    private SlotStatus _status;

    /// <summary>True if the slot was running in the last reading before it became empty, and no answer was missing since then.</summary>
    private bool _wasRunning;

    /// <summary>The first reading that says that the battery of the running slot is gone.</summary>
    private DateTimeOffset? _emptySince;

    #endregion

    #region Properties

    /// <summary>Null if there was no error since the last start, or if the user has seen it.</summary>
    internal SlotAbort? Last { get; private set; }

    #endregion

    #region Internal Methods

    internal void Add(DateTimeOffset time, LiveData data)
    {
        var isNew = data.Status != _status;
        _status = data.Status;

        if (data.Status.IsWorking)
        {
            Last = null;
            _wasRunning = true;
            _emptySince = null;
        }
        else if (data.Status.IsError)
        {
            // The same error may be reported for a while, also after the user has dismissed it.
            Last = isNew ? new SlotAbort(time, data.Status) : Last;
            _wasRunning = false;
        }
        else if (!data.IsSlotEmpty)
        {
            _wasRunning = false;
        }
        else if (_wasRunning)
        {
            CheckMissedError(time);
        }
    }

    /// <summary>Called if an answer is missing or the connection was lost. Nobody knows what has happened to the slot in the meantime.</summary>
    internal void Interrupt() => _wasRunning = false;

    internal void Dismiss() => Last = null;

    #endregion

    #region Private Methods

    /// <summary>
    /// The battery of a running slot can only be gone without an error in between if the error was missed. This needs two readings,
    /// because a poor contact could switch off the LED for a moment.
    /// </summary>
    private void CheckMissedError(DateTimeOffset time)
    {
        if (_emptySince is not { } emptySince)
        {
            _emptySince = time;

            return;
        }

        Last = new SlotAbort(emptySince, SlotStatus.BatteryBreak);
        _wasRunning = false;
    }

    #endregion
}
