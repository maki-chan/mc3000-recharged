using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Extensions;

internal static class BatteryTypeExtensions
{
    #region Constants

    private const byte NiZnAndRamDischarge = 2;
    private const byte NiZnAndRamCycle = 3;

    #endregion

    extension(BatteryType type)
    {
        #region Properties

        /// <summary>The same in every language.</summary>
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

        #region Internal Methods

        internal SlotProgram GetProgram(ChargeMode mode)
        {
            // These types have fewer modes, so the codes after Refresh have another meaning, see ChargeMode.
            if (type is (BatteryType.NiZn or BatteryType.Ram) && mode > ChargeMode.Refresh)
            {
                return (byte)mode switch
                {
                    NiZnAndRamDischarge => SlotProgram.Discharge,
                    NiZnAndRamCycle => SlotProgram.Cycle,
                    _ => SlotProgram.Unknown,
                };
            }

            return mode switch
            {
                ChargeMode.Charge => SlotProgram.Charge,
                ChargeMode.Refresh => SlotProgram.Refresh,
                ChargeMode.StorageOrBreakIn => type.IsLithium ? SlotProgram.Storage : SlotProgram.BreakIn,
                ChargeMode.Discharge => SlotProgram.Discharge,
                ChargeMode.Cycle => SlotProgram.Cycle,
                _ => SlotProgram.Unknown,
            };
        }

        #endregion
    }
}
