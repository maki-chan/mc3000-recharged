using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Extensions;

/// <summary>The names of the battery types, which are the same in every language.</summary>
internal static class BatteryTypeExtensions
{
    extension(BatteryType type)
    {
        #region Properties

        internal string DisplayName => type switch
        {
            BatteryType.LiIon => "Li-ion",
            BatteryType.LiFe => "LiFe",
            BatteryType.LiHv => "LiHV",
            BatteryType.NiMh => "NiMH",
            BatteryType.NiCd => "NiCd",
            BatteryType.NiZn => "NiZn",
            BatteryType.Ram => "RAM",
            BatteryType.Lto => "LTO",
            _ => type.ToString(),
        };

        #endregion
    }
}
