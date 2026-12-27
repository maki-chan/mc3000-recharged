using HidSharp;

namespace Mc3000Recharged.Core.Transport;

/// <summary>A HID device that could be an MC3000.</summary>
public sealed class HidChargerDevice
{
    #region Properties

    internal HidDevice Device { get; }

    #endregion

    #region Constructors

    internal HidChargerDevice(HidDevice device) => Device = device;

    #endregion
}
