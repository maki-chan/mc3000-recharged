namespace Mc3000Recharged.Core.Exceptions;

/// <summary>
/// The charger did not accept the command to start in time, so it is unknown whether the slots start. Watch their live data, and
/// do not send the command again before it is clear.
/// </summary>
public sealed class StartNotConfirmedException(Exception innerException)
    : ChargerException($"It is unknown whether the slots have started. {innerException.Message}", innerException);
