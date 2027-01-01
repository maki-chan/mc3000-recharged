namespace Mc3000Recharged.App.Enums;

/// <summary>Why a recording has ended. The numbers are stored, so they must not change.</summary>
internal enum RecordingEnd
{
    /// <summary>It has not ended, as far as the app knows.</summary>
    None = 0,

    Finished = 1,

    /// <summary>Someone has stopped the slot.</summary>
    Stopped = 2,

    Error = 3,

    /// <summary>Another program or none was running when the app could read the slot again. Nobody knows what happened before.</summary>
    ConnectionLost = 4,
}
