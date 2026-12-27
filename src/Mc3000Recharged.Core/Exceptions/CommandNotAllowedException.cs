namespace Mc3000Recharged.Core.Exceptions;

/// <summary>The command is not on the allow list of the transport.</summary>
public sealed class CommandNotAllowedException(byte command)
    : ChargerException($"Command 0x{command:X2} is not allowed on this connection.")
{
    #region Properties

    internal byte Command { get; } = command;

    #endregion
}
