namespace Mc3000Recharged.Core.Exceptions;

/// <summary>A frame is malformed or has a wrong checksum.</summary>
public sealed class ProtocolException(string message) : ChargerException(message);
