namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The time of the first reading of several slots. Their readings are never taken at the same time, so their curves would not fit
/// together if each of them began at its own first reading.
/// </summary>
internal sealed class TimeOrigin
{
    #region Fields

    private DateTimeOffset? _start;

    #endregion

    #region Internal Methods

    /// <summary>Returns the time since the first call in seconds. The first one of all sets the origin.</summary>
    internal double GetSeconds(DateTimeOffset time) => (time - (_start ??= time)).TotalSeconds;

    #endregion
}
