namespace Mc3000Recharged.Core.Exceptions;

/// <summary>Settings were refused before anything was sent to the charger.</summary>
public sealed class SettingsRejectedException(IReadOnlyList<string> reasons)
    : ChargerException("The settings were not written: " + string.Join(" ", reasons))
{
    #region Properties

    public IReadOnlyList<string> Reasons { get; } = reasons;

    #endregion
}
