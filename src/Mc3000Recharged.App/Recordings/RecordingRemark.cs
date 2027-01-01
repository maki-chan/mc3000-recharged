namespace Mc3000Recharged.App.Recordings;

/// <summary>What the user has added to a recording. It is saved apart from the recording, which may still be running.</summary>
/// <param name="Id">The number of the recording.</param>
/// <param name="IsKept">True if it must not be deleted automatically.</param>
/// <param name="Note">The text of the user, or an empty one.</param>
internal sealed record RecordingRemark(long Id, bool IsKept, string Note);
