namespace Mc3000Recharged.Core.Exceptions;

/// <summary>
/// Settings were sent, but it is not certain that the charger stored them. Read the slot again and check it
/// before starting a program.
/// </summary>
public sealed class SettingsNotVerifiedException(string message, Exception? innerException = null)
    : ChargerException(message, innerException);
