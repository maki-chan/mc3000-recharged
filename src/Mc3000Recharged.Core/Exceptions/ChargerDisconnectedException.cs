namespace Mc3000Recharged.Core.Exceptions;

/// <summary>The connection to the charger is gone.</summary>
public sealed class ChargerDisconnectedException(Exception? innerException = null)
    : ChargerException("The charger is disconnected.", innerException);
