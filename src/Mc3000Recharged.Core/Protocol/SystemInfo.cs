using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>Device information and global settings.</summary>
public sealed record SystemInfo
{
    #region Constants

    /// <summary>Device type reported by an MC3000.</summary>
    internal const string ExpectedDeviceType = "100083";

    #endregion

    #region Fields

    /// <summary>Oldest firmware that settings are written to.</summary>
    public static readonly Version MinimumWriteFirmware = new(1, 12);

    #endregion

    #region Properties

    public required string DeviceType { get; init; }

    public required Version Firmware { get; init; }

    /// <summary>Raw hardware version byte.</summary>
    public byte Hardware { get; internal init; }

    /// <summary>Raw program number of each slot.</summary>
    public required IReadOnlyList<byte> SlotPrograms { get; init; }

    public byte UserInterfaceMode { get; internal init; }

    public TemperatureUnit TemperatureUnit { get; internal init; }

    public byte Beep { get; internal init; }

    public bool HidesLiFe { get; internal init; }

    public bool HidesLiHv { get; internal init; }

    public bool HidesEneloop { get; internal init; }

    public bool HidesNiZn { get; internal init; }

    public byte Display { get; internal init; }

    /// <summary>Raw minimum input voltage setting.</summary>
    public byte MinimumInput { get; internal init; }

    public bool SupportsWriting => IsMc3000 && Firmware >= MinimumWriteFirmware;

    internal bool IsMc3000 => DeviceType == ExpectedDeviceType;

    #endregion
}
