namespace Mc3000Recharged.Core.Exceptions;

/// <summary>The connected HID device is not an MC3000.</summary>
public sealed class UnsupportedDeviceException(string message) : ChargerException(message);
