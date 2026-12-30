using Mc3000Recharged.App.Connection;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>Writes settings to slots, one after the other. Every part of the app that writes settings uses it.</summary>
internal sealed class SettingsWriter(ChargerMonitor monitor, ProgramControlViewModel programControl)
{
    #region Internal Methods

    /// <summary>Tries every slot, even if another one fails.</summary>
    /// <param name="slots">The slots to write to.</param>
    /// <param name="prepare">
    /// Returns the settings that a slot must still have, and those to write. Called for each slot directly before it is written.
    /// </param>
    internal async Task<WriteResult> WriteAsync(
        IReadOnlyList<int> slots, Func<int, Task<(SlotSettings Expected, SlotSettings Wanted)>> prepare)
    {
        var failedSlots = new List<int>();
        var deviations = new List<(int Slot, SlotSettings Wanted, SlotSettings Stored)>();
        ChargerException? reason = null;

        foreach (var slot in slots)
        {
            try
            {
                var (expected, wanted) = await prepare(slot);
                await monitor.WriteSettingsAsync(slot, expected, wanted);
                programControl.Expect(slot, wanted);
            }
            catch (ChargerException exception)
            {
                failedSlots.Add(slot);

                if (exception is SettingsNotVerifiedException { Wanted: { } sent } unverified)
                {
                    // If they were stored after all, the slot may start. Otherwise, the user has to look at the settings first.
                    programControl.Expect(slot, sent);

                    if (unverified.Stored is { } stored)
                    {
                        deviations.Add((slot, sent, stored));
                    }
                }

                // An uncertain result is more important than settings that were certainly not written.
                reason = reason is null || exception is SettingsNotVerifiedException ? exception : reason;
            }
        }

        if (reason is null)
        {
            programControl.ForgetProblems();
        }

        return new WriteResult(failedSlots, reason, deviations);
    }

    #endregion
}
