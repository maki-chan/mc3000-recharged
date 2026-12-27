namespace Mc3000Recharged.Core.Protocol;

/// <summary>Constants shared by all HID reports. Offsets never include the HID report ID.</summary>
internal static class Frame
{
    #region Constants

    internal const int Length = 64;
    internal const int SlotCount = 4;
    internal const byte Start = 0x0F;
    internal const byte End = 0xFF;
    internal const byte WriteAcknowledge = 0xF0;

    #endregion

    #region Internal Methods

    internal static void EnsureSlot(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, SlotCount);
    }

    #endregion
}
