namespace Mc3000Recharged.App.Enums;

/// <summary>Decides on the text and the icon of a recording.</summary>
internal enum RecordingStatus
{
    Charging,
    Discharging,

    /// <summary>The slot runs, but it neither charges nor discharges at the moment.</summary>
    Resting,

    /// <summary>It has not ended, but the charger is not connected.</summary>
    Waiting,
    Finished,
    Stopped,
    Error,
    ConnectionLost,
}
