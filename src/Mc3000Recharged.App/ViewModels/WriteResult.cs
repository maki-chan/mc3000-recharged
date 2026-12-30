using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Exceptions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>What has happened when settings were written to one or more slots.</summary>
/// <param name="FailedSlots">The slots that were not written, or for which this is uncertain.</param>
/// <param name="Reason">The most important reason. Null if everything was written.</param>
/// <param name="Deviations">The slots that reported other settings afterwards than those that were written.</param>
internal sealed record WriteResult(
    IReadOnlyList<int> FailedSlots,
    ChargerException? Reason,
    IReadOnlyList<(int Slot, SlotSettings Wanted, SlotSettings Stored)> Deviations)
{
    #region Constants

    private const string LineSeparator = "\n";

    #endregion

    #region Properties

    internal bool IsSuccess => Reason is null;

    #endregion

    #region Internal Methods

    /// <summary>Explains to the user why the settings were not written.</summary>
    internal (string Title, string Text) DescribeFailure(Localizer localizer)
    {
        var (title, text) = Reason switch
        {
            SettingsNotVerifiedException => (TextKey.UncertainTitle, TextKey.UncertainMessage),
            SettingsChangedException => (TextKey.NotWrittenTitle, TextKey.ChangedMeanwhileMessage),
            SettingsRejectedException => (TextKey.NotWrittenTitle, TextKey.WriteRejectedMessage),
            _ => (TextKey.NotWrittenTitle, TextKey.WriteFailedMessage),
        };

        return (localizer.Format(title, localizer.NameSlots(FailedSlots)), localizer[text]);
    }

    /// <summary>Returns one line for each value that the charger has not stored as it was written. Null if there is none.</summary>
    /// <param name="fields">One field for each setting, no matter what it currently shows.</param>
    internal string? DescribeDeviations(IReadOnlyList<SettingField> fields)
    {
        return Deviations.Count == 0
            ? null
            : string.Join(
                LineSeparator,
                Deviations.SelectMany(x => fields.Select(field => field.DescribeDeviation(x.Slot, x.Wanted, x.Stored)).OfType<string>()));
    }

    #endregion
}
