namespace Mc3000Recharged.Core.Exceptions;

/// <summary>No slot was started, because at least one slot has settings that are not allowed or cannot be checked.</summary>
public sealed class StartRejectedException(IReadOnlyList<int> slots, IReadOnlyList<string> reasons)
    : ChargerException("No slot was started: " + string.Join(" ", reasons))
{
    #region Properties

    /// <summary>Zero-based indexes of the slots with these settings.</summary>
    public IReadOnlyList<int> Slots { get; } = slots;

    #endregion
}
