namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Keeps the readings of all slots together below a limit, so that the memory of the computer never runs out. If they need more, the
/// oldest ones are thinned out.
/// </summary>
internal sealed class HistoryLimiter
{
    #region Fields

    private readonly IReadOnlyList<SlotHistory> _histories;

    #endregion

    #region Properties

    /// <summary>The most memory for all readings. A lower limit applies at once.</summary>
    internal long MaximumBytes
    {
        get;
        set
        {
            field = value;

            if (Apply())
            {
                // Otherwise, it could take hours until the computer can use the memory for something else.
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            }
        }
    }

    #endregion

    #region Constructors

    internal HistoryLimiter(IReadOnlyList<SlotHistory> histories, long maximumBytes)
    {
        _histories = histories;
        MaximumBytes = maximumBytes;

        foreach (var history in histories)
        {
            history.Changed += (_, _) => Apply();
        }
    }

    #endregion

    #region Private Methods

    /// <summary>Returns true if anything was thinned out.</summary>
    private bool Apply()
    {
        var hasChanged = false;

        // Beginning with the slot that needs the most memory, so that the others keep their details.
        while (_histories.Sum(history => history.Bytes) > MaximumBytes
            && _histories.OrderByDescending(history => history.Bytes).Any(history => history.ThinOut()))
        {
            hasChanged = true;
        }

        return hasChanged;
    }

    #endregion
}
