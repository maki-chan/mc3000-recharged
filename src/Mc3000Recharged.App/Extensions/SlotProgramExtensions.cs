using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Extensions;

internal static class SlotProgramExtensions
{
    extension(SlotProgram program)
    {
        #region Properties

        /// <summary>The text for a known program, or <see cref="TextKey.UnknownValue"/>, which needs the number of the mode.</summary>
        internal TextKey Text => program switch
        {
            SlotProgram.Charge => TextKey.ModeCharge,
            SlotProgram.Refresh => TextKey.ModeRefresh,
            SlotProgram.Storage => TextKey.ModeStorage,
            SlotProgram.BreakIn => TextKey.ModeBreakIn,
            SlotProgram.Discharge => TextKey.ModeDischarge,
            SlotProgram.Cycle => TextKey.ModeCycle,
            _ => TextKey.UnknownValue,
        };

        #endregion
    }
}
