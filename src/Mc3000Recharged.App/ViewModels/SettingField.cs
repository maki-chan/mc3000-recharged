using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>One setting of all selected slots.</summary>
internal abstract class SettingField : ObservableObject
{
    #region Constants

    private const string DescriptionSeparator = "; ";

    #endregion

    #region Fields

    private readonly Action _changed;
    private bool _isRefreshing;

    #endregion

    #region Properties

    public string Label => Localizer[IsStorageVoltage ? TextKey.StorageVoltage : Setting.Text];

    /// <summary>False if the settings of this charger can only be read.</summary>
    public bool CanEdit { get; }

    /// <summary>True if the selected slots have different values.</summary>
    public bool IsMixed => Draft.GetCommonValue(Setting) is null;

    public bool IsChanged => Draft.IsChanged(Setting);

    /// <summary>False if the setting belongs to the section "More settings".</summary>
    public bool IsImportant => Draft.Wanted.Any(slot => slot.Settings.IsImportant(Setting));

    /// <summary>The value and its unit, for a charger that can only be read.</summary>
    public string ReadOnlyText => Draft.GetCommonValue(Setting) is null
        ? Localizer[TextKey.Mixed]
        : DescribeShortly(Draft.Wanted.First().Settings);

    /// <summary>Explains the value below its name. An error is more important.</summary>
    public string? Hint
    {
        get
        {
            if (Error is not null || IsMixed)
            {
                return null;
            }

            if (!IsChanged)
            {
                return GetGeneralHint();
            }

            var originals = GroupOriginals();

            return originals.Count == 1 ? Localizer.Format(TextKey.ChangedFrom, originals[0].Text) : Localizer[TextKey.ChangedFromMixed];
        }
    }

    /// <summary>
    /// Shows which slots have which value, if they differ. After the user has entered a common value, these are the values before.
    /// </summary>
    public IReadOnlyList<ValueGroup> Groups
    {
        get
        {
            if (IsMixed)
            {
                return GroupValues(Draft.Wanted);
            }

            return Error is null && IsChanged && GroupOriginals() is { Count: > 1 } originals ? originals : [];
        }
    }

    /// <summary>Everything that is shown below the name, for screen readers.</summary>
    public string Description
    {
        get
        {
            var texts = new[] { Error, Hint }.OfType<string>().Concat(Groups.Select(group => group.Description));

            return string.Join(DescriptionSeparator, texts);
        }
    }

    /// <summary>Why the value cannot be written.</summary>
    public string? Error => CanEdit ? FindError() : null;

    /// <summary>
    /// False if the settings can only be read, and while the controls read the new values. What a control sets then does not come
    /// from the user.
    /// </summary>
    private protected bool AcceptsInput => CanEdit && !_isRefreshing;

    private protected SlotSetting Setting { get; }

    private protected SettingsDraft Draft { get; }

    private protected Localizer Localizer { get; }

    private bool IsStorageVoltage => Setting == SlotSetting.ChargeEndVoltage
        && Draft.Wanted.Any()
        && Draft.Wanted.All(slot => slot.Settings.Program == SlotProgram.Storage);

    #endregion

    #region Constructors

    /// <param name="setting">The setting that is shown.</param>
    /// <param name="draft">Holds the values.</param>
    /// <param name="localizer">Supplies the texts.</param>
    /// <param name="canEdit">False if the settings of this charger can only be read.</param>
    /// <param name="changed">Called after the user has changed the value.</param>
    private protected SettingField(SlotSetting setting, SettingsDraft draft, Localizer localizer, bool canEdit, Action changed)
    {
        Setting = setting;
        Draft = draft;
        Localizer = localizer;
        _changed = changed;
        CanEdit = canEdit;
    }

    #endregion

    #region Internal Methods

    internal void Refresh()
    {
        _isRefreshing = true;
        PrepareRefresh();
        RaiseAllChanged();
        _isRefreshing = false;
    }

    /// <summary>Says what the charger has stored instead of the value that was written. Null if both are the same.</summary>
    internal string? DescribeDeviation(int slot, SlotSettings wanted, SlotSettings stored)
    {
        // The same number is a deviation too if its unit is another one.
        return wanted.Get(Setting) == stored.Get(Setting) && Describe(wanted) == Describe(stored)
            ? null
            : Localizer.Format(TextKey.Deviation, slot + 1, Localizer[Setting.Text], Describe(stored), Describe(wanted));
    }

    /// <summary>Shows the value of the draft again instead of the text that was entered.</summary>
    internal virtual void ForgetInput()
    {
    }

    #endregion

    #region Protected Methods

    /// <summary>Returns the value with its unit.</summary>
    private protected abstract string Describe(SlotSettings settings);

    /// <summary>Returns the value for a place where long texts do not fit.</summary>
    private protected virtual string DescribeShortly(SlotSettings settings) => Describe(settings);

    private protected abstract string? FindError();

    /// <summary>Called before the controls read the new values.</summary>
    private protected virtual void PrepareRefresh()
    {
    }

    private protected virtual string? GetGeneralHint() => null;

    private protected void ReportChange() => _changed();

    #endregion

    #region Private Methods

    private IReadOnlyList<ValueGroup> GroupOriginals() => GroupValues(Draft.Originals.Select(slot => (slot.Key, slot.Value)));

    /// <summary>The first slot of each group decides about the order.</summary>
    private IReadOnlyList<ValueGroup> GroupValues(IEnumerable<(int Slot, SlotSettings Settings)> slots)
    {
        // The same mode can have different names, because they depend on the battery type.
        return
        [
            .. slots.OrderBy(slot => slot.Slot)
                .GroupBy(slot => (Value: slot.Settings.Get(Setting), Text: Describe(slot.Settings)), slot => slot.Slot)
                .Select(group => CreateGroup([.. group], group.Key.Text)),
        ];
    }

    private ValueGroup CreateGroup(int[] slots, string text)
    {
        return new ValueGroup(
            [.. slots.Select(slot => (slot + 1).ToString(Localizer.Culture))],
            text,
            Localizer.Format(TextKey.SlotValue, Localizer.NameSlots(slots), text));
    }

    #endregion
}
