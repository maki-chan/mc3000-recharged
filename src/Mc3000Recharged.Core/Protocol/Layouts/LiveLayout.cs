using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Protocol.Layouts;

/// <summary>Byte positions in the response to <see cref="ChargerCommand.ReadLive"/>.</summary>
internal static class LiveLayout
{
    #region Constants

    internal const int BatteryType = 2;
    internal const int Mode = 3;
    internal const int Cycle = 4;
    internal const int Status = 5;
    internal const int Elapsed = 6;
    internal const int Voltage = 8;
    internal const int Current = 10;
    internal const int Capacity = 12;

    /// <summary>In tenths of a degree, in the unit that the charger is set to. See <see cref="BatteryTemperatureMask"/>.</summary>
    internal const int BatteryTemperature = 14;

    internal const int InternalResistance = 16;

    /// <summary>
    /// The real charger sends this instead of a resistance while there is a battery in the slot, but no measurement yet.
    /// </summary>
    internal const int ResistanceNotMeasured = ushort.MaxValue;

    /// <summary>In tenths of a degree, in the unit that the charger is set to.</summary>
    internal const int ChargerTemperature = 18;

    internal const int Energy = 20;

    internal const int Power = 22;

    /// <summary>The digit after the decimal point of the capacity.</summary>
    internal const int CapacityTenths = 24;

    /// <summary>
    /// The LEDs of all slots, in the answer for every slot. The lower half has one bit for each red LED, beginning with slot 1, and
    /// the upper half one for each green LED.
    /// </summary>
    internal const int Leds = 27;

    /// <summary>The distance between the bits of the red and the green LED of a slot.</summary>
    internal const int GreenLedShift = 4;

    /// <summary>Removes the top bit of the battery temperature, because its meaning is unknown.</summary>
    internal const int BatteryTemperatureMask = 0x7FFF;

    #endregion
}
