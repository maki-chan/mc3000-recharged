namespace Mc3000Recharged.App.Recordings;

/// <summary>A change that has to be saved.</summary>
/// <param name="Recording">The new state of the recording.</param>
/// <param name="Reading">The last reading of the recording if it is new, otherwise null.</param>
internal sealed record RecordingUpdate(Recording Recording, RecordedReading? Reading = null);
