namespace Mc3000Recharged.Core.Tests.Support;

/// <summary>Responses recorded from a real MC3000 with firmware 1.27 and empty slots.</summary>
internal static class RealResponses
{
    #region Constants

    private const string SettingsAfterSlot = "00 00 00 00 00 03 E8 01 F4 0C E4 10 68 00 64 01 F4 01 00 00 03 03 00 00 2D 00 B4";

    #endregion

    #region Properties

    /// <summary>The last byte is left over from the previous response of the charger. It is not a checksum.</summary>
    internal static byte[] System { get; } = Create(
        "5A 00 00 00 00 00 00 00 00 01 00 01 00 00 01 F8 31 30 30 30 38 33 01 00 00 00 00 01 1B 16 00 A1", 0xEB);

    /// <summary>One response per slot.</summary>
    internal static IReadOnlyList<byte[]> Settings { get; } =
    [
        Create($"5F 00 {SettingsAfterSlot}", 0xE8),
        Create($"5F 01 {SettingsAfterSlot}", 0xE9),
        Create($"5F 02 {SettingsAfterSlot}", 0xEA),
        Create($"5F 03 {SettingsAfterSlot}", 0xEB),
    ];

    /// <summary>One response per slot.</summary>
    internal static IReadOnlyList<byte[]> Live { get; } =
    [
        Create("55 00 00 00 00 00 00 00 00 00 00 00 00 00 00 E4 00 00 00 E1", 0x1A),
        Create("55 01 00 00 00 00 00 00 00 00 00 00 00 00 00 E6 00 00 00 E1", 0x1D),
        Create("55 02 00 00 00 00 00 00 00 00 00 00 00 00 00 E6 00 00 00 E1", 0x1E),
        Create("55 03 00 00 00 00 00 00 00 00 00 00 00 00 00 E8 00 00 00 E1", 0x21),
    ];

    #endregion

    #region Private Methods

    /// <summary>All bytes between the given ones and the last one were zero.</summary>
    private static byte[] Create(string start, byte last)
    {
        var frame = new byte[64];
        Convert.FromHexString(start.Replace(" ", "")).CopyTo(frame, 0);
        frame[63] = last;

        return frame;
    }

    #endregion
}
