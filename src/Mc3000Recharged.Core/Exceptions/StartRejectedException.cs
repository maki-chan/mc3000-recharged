using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Exceptions;

/// <summary>No slot was started, because of a problem with at least one slot.</summary>
public sealed class StartRejectedException(StartRejectionReason reason, IReadOnlyList<int> slots, IReadOnlyList<string> details)
    : ChargerException("No slot was started: " + string.Join(" ", details))
{
    #region Properties

    /// <summary>If there are several problems, this is the first one in the order of the enum.</summary>
    public StartRejectionReason Reason { get; } = reason;

    /// <summary>Zero-based indexes of the slots with this problem.</summary>
    public IReadOnlyList<int> Slots { get; } = slots;

    #endregion
}
