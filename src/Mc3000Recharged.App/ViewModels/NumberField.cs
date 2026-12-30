using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A setting that is entered as a number.</summary>
internal sealed class NumberField : SettingField
{
    #region Constants

    private const string HintSeparator = ", ";

    #endregion

    #region Fields

    /// <summary>What the user has entered, exactly as it was typed. Null if the text comes from the draft.</summary>
    private string? _input;

    private bool _isInputInvalid;

    #endregion

    #region Properties

    public string Unit => Format.Unit;

    /// <summary>Shown in an empty field.</summary>
    public string? Placeholder => IsMixed ? Localizer[TextKey.Mixed] : null;

    public string Text
    {
        get => _input ?? (Draft.GetCommonValue(Setting) is { } value ? Format.Format(value, Localizer.Culture) : "");
        set
        {
            if (AcceptsInput && value != Text)
            {
                Enter(value);
            }
        }
    }

    /// <summary>True to always explain below the name which values are allowed, and not only after a mistake.</summary>
    internal bool ShowsRange { get; init; }

    private ValueFormat Format => Setting.GetFormat(Draft.TemperatureUnit);

    #endregion

    #region Constructors

    internal NumberField(SlotSetting setting, SettingsDraft draft, Localizer localizer, bool canEdit, Action changed)
        : base(setting, draft, localizer, canEdit, changed)
    {
    }

    #endregion

    #region Internal Methods

    internal override void ForgetInput()
    {
        _input = null;
        _isInputInvalid = false;
    }

    #endregion

    #region Protected Methods

    private protected override string Describe(SlotSettings settings)
    {
        var value = settings.Get(Setting);

        if (value == 0 && Setting.ZeroText is not null)
        {
            return Localizer[TextKey.ValueOff];
        }

        var format = Setting.GetFormat(settings.TemperatureUnit);

        return $"{format.FormatForReading(value, Localizer.Culture)} {format.Unit}".TrimEnd();
    }

    private protected override string? GetGeneralHint()
    {
        if (!CanEdit)
        {
            return null;
        }

        var zero = Setting.ZeroText is { } key ? Localizer[key] : null;
        var range = ShowsRange ? Draft.Wanted.Select(slot => slot.Settings.GetRange(Setting)).FirstOrDefault() : null;

        // The text for 0 also says what it means, so the range does not have to mention it.
        string?[] parts = [range is { } allowed ? Describe(allowed with { AllowsZero = false }) : null, zero];
        var texts = parts.OfType<string>().ToArray();

        return texts.Length > 0 ? string.Join(HintSeparator, texts) : null;
    }

    private protected override string? FindError()
    {
        if (_isInputInvalid)
        {
            return Localizer[TextKey.EnterNumber];
        }

        var slots = Draft.Wanted.Select(slot => (slot.Slot, Value: slot.Settings.Get(Setting), Range: slot.Settings.GetRange(Setting))).ToArray();

        foreach (var (slot, value, range) in slots)
        {
            if (range is not { } allowed)
            {
                continue;
            }

            if (!allowed.Includes(value))
            {
                var text = Describe(allowed);

                return slots.All(x => x.Range == range)
                    ? Localizer.Format(TextKey.AllowedValues, text)
                    : Localizer.Format(TextKey.SlotAllowedValues, slot + 1, text);
            }

            if (value % allowed.Step != 0)
            {
                return Localizer.Format(TextKey.AllowedSteps, Format.Format(allowed.Step, Localizer.Culture), Format.Unit);
            }
        }

        return null;
    }

    #endregion

    #region Private Methods

    private void Enter(string? text)
    {
        ForgetInput();
        Draft.Reset(Setting);

        // An empty field with different values leaves them as they are.
        if (!string.IsNullOrWhiteSpace(text) || !IsMixed)
        {
            _input = text ?? "";
            _isInputInvalid = !Format.TryParse(text, out var value);

            if (!_isInputInvalid)
            {
                Draft.Change(Setting, value);
            }
        }

        ReportChange();
    }

    private string Describe(AllowedRange range)
    {
        return Localizer.Format(
            range.AllowsZero ? TextKey.RangeOrZero : TextKey.Range,
            Format.FormatForReading(range.Minimum, Localizer.Culture),
            Format.FormatForReading(range.Maximum, Localizer.Culture),
            Format.Unit).TrimEnd();
    }

    #endregion
}
