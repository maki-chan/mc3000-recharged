using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Recordings;

/// <summary>What is known about one program of one slot, without its readings.</summary>
/// <param name="Id">Unique in one file.</param>
/// <param name="Slot">Zero-based slot index.</param>
/// <param name="StartedAt">In whole milliseconds. If the start is missing, it is calculated from the program time of the charger.</param>
internal sealed record Recording(long Id, int Slot, DateTimeOffset StartedAt)
{
    #region Properties

    /// <summary>The last reading while the program was running.</summary>
    internal DateTimeOffset LastReadingAt { get; init; } = StartedAt;

    internal RecordingEnd End { get; init; }

    /// <summary>The error that has stopped the slot. Null if there was none.</summary>
    internal SlotStatus? Error { get; init; }

    /// <summary>True if the program was already running when the app began to record it.</summary>
    internal bool IsStartMissing { get; init; }

    internal BatteryType BatteryType { get; init; }

    internal ChargeMode Mode { get; init; }

    /// <summary>The unit that the charger was set to. All stored temperatures are in °C, except the one in the settings.</summary>
    internal TemperatureUnit TemperatureUnit { get; init; }

    /// <summary>The settings of the slot during the program. Null if they could not be read.</summary>
    internal SlotSettings? Settings { get; init; }

    /// <summary>
    /// The name of the preset with these settings at the start of the recording. It stays the same if the preset is changed later.
    /// </summary>
    internal string? PresetName { get; init; }

    /// <summary>The last program time of the charger, which cannot exceed about 18.2 hours.</summary>
    internal TimeSpan Elapsed { get; init; }

    internal int ReadingCount { get; init; }

    internal decimal? MaximumTemperatureC { get; init; }

    /// <summary>The last measurement.</summary>
    internal int? ResistanceMilliohm { get; init; }

    internal IReadOnlyList<RecordedStep> Steps { get; init; } = [];

    /// <summary>True if the user wants to protect it from being deleted automatically.</summary>
    internal bool IsKept { get; init; }

    /// <summary>The text of the user. Empty if there is none.</summary>
    internal string Note { get; init; } = "";

    /// <summary>True if the program has not ended, as far as the app knows.</summary>
    internal bool IsUnfinished => End == RecordingEnd.None;

    /// <summary>The time between the start and the last reading, also if the charger has counted it again for each step.</summary>
    internal TimeSpan Duration => LastReadingAt - StartedAt;

    /// <summary>
    /// The step whose capacity says the most about the battery: the last discharge, or the last charge if there was none. Null if there
    /// was neither.
    /// </summary>
    internal RecordedStep? Result => Steps.LastOrDefault(step => step.Status == SlotStatus.Discharge)
        ?? Steps.LastOrDefault(step => step.Status == SlotStatus.Charge);

    #endregion
}
