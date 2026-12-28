using System.Collections.ObjectModel;
using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A setting with a fixed list of options.</summary>
internal sealed class ChoiceField : SettingField
{
    #region Constants

    /// <summary>Between the names of the same mode for different battery types.</summary>
    private const string NameSeparator = " / ";

    /// <summary>Between the steps of a cycle.</summary>
    private const string StepSeparator = " → ";

    #endregion

    #region Fields

    private readonly int[] _values;

    #endregion

    #region Properties

    /// <summary>
    /// Always contains the same objects, because a combo box can show a wrong selection after its options were replaced. A value
    /// that cannot be chosen is only added while a slot has it.
    /// </summary>
    public ObservableCollection<SettingOption> Options { get; }

    public SettingOption? SelectedOption
    {
        get => Draft.GetCommonValue(Setting) is { } value ? Options.FirstOrDefault(option => option.Value == value) : null;
        set
        {
            // Null only means that the list has changed.
            if (!AcceptsInput || value is null || value.Value == Draft.GetCommonValue(Setting))
            {
                return;
            }

            Draft.Change(Setting, value.Value);
            ReportChange();
        }
    }

    /// <summary>Shown if there is no common value.</summary>
    public string Placeholder => Localizer[TextKey.Mixed];

    #endregion

    #region Constructors

    internal ChoiceField(SlotSetting setting, SettingsDraft draft, Localizer localizer, bool canEdit, Action changed)
        : base(setting, draft, localizer, canEdit, changed)
    {
        _values = setting switch
        {
            SlotSetting.BatteryType => [.. Enum.GetValues<BatteryType>().Where(SettingsValidator.IsWritable).Select(type => (int)type)],
            SlotSetting.Mode => GetValues<ChargeMode>(),
            SlotSetting.CycleMode => GetValues<CycleMode>(),
            SlotSetting.TrickleTime => GetValues<TrickleTime>(),
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "This setting has no fixed list of options."),
        };
        Options = [.. _values.Select(CreateOption)];
    }

    #endregion

    #region Protected Methods

    private protected override void PrepareRefresh()
    {
        var values = _values.Union(Draft.Wanted.Select(slot => slot.Settings.Get(Setting))).ToArray();

        foreach (var option in Options.Where(option => !values.Contains(option.Value)).ToArray())
        {
            Options.Remove(option);
        }

        foreach (var value in values.Except(Options.Select(option => option.Value)).ToArray())
        {
            Options.Add(CreateOption(value));
        }

        foreach (var option in Options)
        {
            option.Refresh();
        }
    }

    private protected override string Describe(SlotSettings settings)
    {
        return Setting == SlotSetting.Mode ? GetText(settings.Program, settings.Mode) : GetText(settings.Get(Setting));
    }

    private protected override string DescribeShortly(SlotSettings settings)
    {
        return Setting == SlotSetting.CycleMode ? GetShortText(settings.Get(Setting)) : Describe(settings);
    }

    private protected override string? GetGeneralHint() => Setting == SlotSetting.CycleMode ? Localizer[TextKey.CycleModeHint] : null;

    private protected override string? FindError()
    {
        return Draft.Wanted.All(slot => _values.Contains(slot.Settings.Get(Setting))) ? null : Localizer[TextKey.ChooseKnownValue];
    }

    #endregion

    #region Private Methods

    private static int[] GetValues<T>()
        where T : struct, Enum
    {
        return [.. Enum.GetValues<T>().Select(value => Convert.ToInt32(value))];
    }

    private SettingOption CreateOption(int value) => new(value, () => GetText(value), () => GetShortText(value));

    private string GetText(int value)
    {
        return Setting switch
        {
            SlotSetting.BatteryType when Enum.IsDefined((BatteryType)value) => ((BatteryType)value).DisplayName,
            SlotSetting.Mode => GetModeText((ChargeMode)value),
            SlotSetting.CycleMode => GetCycleText(value, TextKey.ModeCharge, TextKey.ModeDischarge),
            SlotSetting.TrickleTime => (TrickleTime)value switch
            {
                TrickleTime.Off => Localizer[TextKey.ValueOff],
                TrickleTime.End => Localizer[TextKey.TrickleTimeEnd],
                TrickleTime.Rest => Localizer[TextKey.TrickleTimeRest],
                _ => GetUnknownText(value),
            },
            _ => GetUnknownText(value),
        };
    }

    private string GetShortText(int value)
    {
        return Setting == SlotSetting.CycleMode ? GetCycleText(value, TextKey.CycleChargeShort, TextKey.CycleDischargeShort) : GetText(value);
    }

    private string GetCycleText(int value, TextKey charge, TextKey discharge)
    {
        TextKey[] steps = (CycleMode)value switch
        {
            CycleMode.ChargeDischarge => [charge, discharge],
            CycleMode.ChargeDischargeCharge => [charge, discharge, charge],
            CycleMode.DischargeCharge => [discharge, charge],
            CycleMode.DischargeChargeDischarge => [discharge, charge, discharge],
            _ => [],
        };

        return steps.Length > 0 ? string.Join(StepSeparator, steps.Select(step => Localizer[step])) : GetUnknownText(value);
    }

    /// <summary>Some modes have another name for another battery type, for example storage and break-in.</summary>
    private string GetModeText(ChargeMode mode)
    {
        var names = Draft.Wanted.Select(slot => GetText(slot.Settings.BatteryType.GetProgram(mode), mode)).Distinct();

        return string.Join(NameSeparator, names);
    }

    private string GetText(SlotProgram program, ChargeMode mode) => Localizer.Format(program.Text, (int)mode);

    private string GetUnknownText(int value) => Localizer.Format(TextKey.UnknownValue, value);

    #endregion
}
