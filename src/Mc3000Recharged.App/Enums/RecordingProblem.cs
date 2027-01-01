namespace Mc3000Recharged.App.Enums;

/// <summary>Why nothing can be recorded.</summary>
internal enum RecordingProblem
{
    NotWritable,

    /// <summary>Another program has the file open.</summary>
    InUse,
    DiskFull,

    /// <summary>The file is damaged, or it does not contain recordings. It stays as it is.</summary>
    Damaged,

    /// <summary>A newer version of the app has changed the file. It stays as it is.</summary>
    NewerApp,
}

/// <summary>Tells problems that can go away from those that cannot.</summary>
internal static class RecordingProblemExtensions
{
    extension(RecordingProblem problem)
    {
        #region Properties

        /// <summary>True if it makes sense to try it again.</summary>
        internal bool IsTemporary => problem is RecordingProblem.NotWritable or RecordingProblem.InUse or RecordingProblem.DiskFull;

        internal TextKey Text => problem switch
        {
            RecordingProblem.InUse => TextKey.RecordingInUse,
            RecordingProblem.DiskFull => TextKey.RecordingDiskFull,
            RecordingProblem.Damaged => TextKey.RecordingDamaged,
            RecordingProblem.NewerApp => TextKey.RecordingNewerApp,
            _ => TextKey.RecordingNotWritable,
        };

        #endregion
    }
}
