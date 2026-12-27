using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol.Layouts;

/// <summary>Byte positions in the response to <see cref="ChargerCommand.ReadSystem"/>.</summary>
internal static class SystemLayout
{
    #region Constants

    /// <summary>One byte per slot.</summary>
    internal const int SlotPrograms = 3;

    internal const int UserInterfaceMode = 7;
    internal const int TemperatureUnit = 8;
    internal const int Beep = 9;
    internal const int HidesLiFe = 10;
    internal const int HidesLiHv = 11;
    internal const int HidesEneloop = 12;
    internal const int HidesNiZn = 13;
    internal const int Display = 14;
    internal const int MinimumInput = 15;
    internal const int DeviceType = 16;
    internal const int FirmwareMajor = 27;
    internal const int FirmwareMinor = 28;
    internal const int Hardware = 29;

    /// <summary>The two's complement of the sum of all bytes from the device type on, so all of them together are 0.</summary>
    internal const int Checksum = 31;

    /// <summary>Number of ASCII characters of the device type.</summary>
    internal const int DeviceTypeLength = 6;

    #endregion
}
