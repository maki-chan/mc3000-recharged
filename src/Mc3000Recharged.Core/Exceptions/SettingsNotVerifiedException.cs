using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Exceptions;

/// <summary>
/// Settings were sent, but it is not certain that the charger stored them. Read the slot again and check it
/// before starting a program.
/// </summary>
public sealed class SettingsNotVerifiedException(string message, Exception? innerException = null)
    : ChargerException(message, innerException)
{
    #region Properties

    /// <summary>The settings that were sent.</summary>
    public SlotSettings? Wanted { get; internal init; }

    /// <summary>The settings that the charger reported afterwards. Null if they could not be read.</summary>
    public SlotSettings? Stored { get; internal init; }

    #endregion
}
