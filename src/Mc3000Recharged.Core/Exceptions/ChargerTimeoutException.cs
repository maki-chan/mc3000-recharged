namespace Mc3000Recharged.Core.Exceptions;

/// <summary>The charger did not answer in time.</summary>
public sealed class ChargerTimeoutException(string message) : ChargerException(message);
