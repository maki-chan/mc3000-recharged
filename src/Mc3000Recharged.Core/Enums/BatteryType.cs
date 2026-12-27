namespace Mc3000Recharged.Core.Enums;

/// <summary>The battery types that a slot can be set to. Values read from the charger can be outside this list.</summary>
public enum BatteryType : byte
{
    LiIon = 0,
    LiFe = 1,
    LiHv = 2,
    NiMh = 3,
    NiCd = 4,
    NiZn = 5,
    Eneloop = 6,
    Ram = 7,
    Lto = 8,
}

/// <summary>Properties of the battery types.</summary>
public static class BatteryTypeExtensions
{
    extension(BatteryType type)
    {
        #region Properties

        /// <summary>True for Li-Ion, LiFe, LiHV and LTO, which have a storage mode and allow up to 3 A.</summary>
        public bool IsLithium => type is BatteryType.LiIon or BatteryType.LiFe or BatteryType.LiHv or BatteryType.Lto;

        #endregion
    }
}
