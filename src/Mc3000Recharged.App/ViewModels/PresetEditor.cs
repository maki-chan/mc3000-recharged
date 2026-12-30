using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// One preset in the list, together with the changes that were not saved yet. Each preset has its own editor, so choosing another one
/// never loses anything.
/// </summary>
internal sealed class PresetEditor : ObservableObject
{
    #region Constants

    /// <summary>A preset has the settings of a single slot, so the draft only has this one.</summary>
    private const int DraftSlot = 0;

    #endregion

    #region Fields

    private readonly PresetService _presets;
    private readonly Localizer _localizer;
    private readonly Action _changed;
    private readonly SettingsDraft _draft = new();
    private string _name;

    /// <summary>What the user has entered. Null if the text comes from the preset.</summary>
    private string? _capacityInput;

    private int _capacity;

    #endregion

    #region Properties

    /// <summary>The name in the list, which only changes when the preset is saved.</summary>
    public string Title => Original?.Name ?? _localizer[TextKey.NewPreset];

    /// <summary>The second line in the list. Shows what is saved.</summary>
    public string Summary => Original is { } preset ? _localizer.Summarize(preset.Settings) : _localizer[TextKey.PresetNotSavedYet];

    /// <summary>Null if the capacity is unknown.</summary>
    public string? CapacityText => Original is { NominalCapacityMah: > 0 and var capacity }
        ? $"{CapacityFormat.FormatForReading(capacity, _localizer.Culture)} {CapacityFormat.Unit}"
        : null;

    /// <summary>True if there are changes that are lost when the app ends.</summary>
    public bool HasChanges => Original is null
        || _draft.ChangeCount > 0
        || HasFieldErrors
        || _name.Trim() != Original.Name
        || _capacity != Original.NominalCapacityMah
        || CapacityError is not null;

    /// <summary>For the list, where a new preset already says that it was not saved yet.</summary>
    public bool IsChangeVisible => Original is not null && HasChanges;

    /// <summary>A new preset has to be saved first.</summary>
    public bool CanDuplicate => Original is not null && IsValid;

    /// <summary>A new preset can only be discarded.</summary>
    public bool CanDelete => Original is not null;

    public string Name
    {
        get => _name;
        set
        {
            // A text box can report null for an empty text.
            var name = (string?)value ?? "";

            if (_name != name)
            {
                _name = name;
                OnChanged();
            }
        }
    }

    public string? NameError => _presets.CheckName(_name, Original) is { } key ? _localizer[key] : null;

    public string Capacity
    {
        get => _capacityInput ?? CapacityFormat.Format(_capacity, _localizer.Culture);
        set
        {
            if (value == Capacity)
            {
                return;
            }

            _capacityInput = (string?)value ?? "";

            if (CapacityFormat.TryParse(_capacityInput, out var capacity))
            {
                _capacity = capacity;
            }

            OnChanged();
        }
    }

    public string CapacityUnit => CapacityFormat.Unit;

    public string? CapacityError
    {
        get
        {
            if (_capacityInput is not null && !CapacityFormat.TryParse(_capacityInput, out _))
            {
                return _localizer[TextKey.EnterNumber];
            }

            return _capacity <= Preset.MaximumNominalCapacityMah
                ? null
                : _localizer.Format(
                    TextKey.AllowedValues,
                    _localizer.Format(
                        TextKey.Range, 0, CapacityFormat.FormatForReading(Preset.MaximumNominalCapacityMah, _localizer.Culture), CapacityUnit));
        }
    }

    public IReadOnlyList<SettingField> BatteryFields { get; }

    public IReadOnlyList<SettingField> ProgramFields { get; }

    public IReadOnlyList<SettingField> ProtectionFields { get; }

    public IReadOnlyList<SettingField> AfterChargingFields { get; }

    /// <summary>Also contains the fields of the program, because those that are not important now are shown here.</summary>
    public IReadOnlyList<SettingField> MoreFields { get; }

    public bool IsMoreOpen
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>The saved preset. Null until a new one is saved.</summary>
    internal Preset? Original { get; private set; }

    /// <summary>One field for each setting.</summary>
    internal IReadOnlyList<SettingField> Fields { get; }

    /// <summary>True if this could be saved, no matter whether there are changes.</summary>
    internal bool IsValid => !HasFieldErrors
        && NameError is null
        && CapacityError is null
        && SettingsValidator.Validate(Wanted).Count == 0;

    private static ValueFormat CapacityFormat => SlotSetting.CapacityLimit.GetFormat(TemperatureUnit.Celsius);

    private bool HasFieldErrors => Fields.Any(x => x.Error is not null);

    private SlotSettings Wanted => _draft.Wanted.Single().Settings;

    #endregion

    #region Constructors

    /// <param name="original">Null for a new preset.</param>
    /// <param name="content">What the fields show at first.</param>
    /// <param name="unit">The unit in which the temperature is shown and entered.</param>
    /// <param name="presets">Checks the name and saves the preset.</param>
    /// <param name="localizer">Supplies the texts.</param>
    /// <param name="changed">Called after the user has changed anything.</param>
    internal PresetEditor(Preset? original, Preset content, TemperatureUnit unit, PresetService presets, Localizer localizer, Action changed)
    {
        _presets = presets;
        _localizer = localizer;
        _changed = changed;
        Original = original;
        _name = content.Name;
        _capacity = content.NominalCapacityMah;
        Load(content.Settings.ConvertTo(unit));
        BatteryFields = [CreateChoice(SlotSetting.BatteryType), CreateNumber(SlotSetting.CapacityLimit)];
        ProgramFields =
        [
            CreateChoice(SlotSetting.Mode),
            CreateNumber(SlotSetting.ChargeCurrent),
            CreateNumber(SlotSetting.ChargeEndVoltage),
            CreateNumber(SlotSetting.DischargeCurrent),
            CreateNumber(SlotSetting.DischargeEndVoltage),
            CreateChoice(SlotSetting.CycleMode),
            CreateNumber(SlotSetting.Cycles),
            CreateNumber(SlotSetting.DeltaPeak),
        ];
        ProtectionFields = [CreateNumber(SlotSetting.CutOffTemperature), CreateNumber(SlotSetting.TimeLimit)];
        AfterChargingFields =
        [
            CreateNumber(SlotSetting.TrickleCurrent),
            CreateChoice(SlotSetting.TrickleTime),
            CreateNumber(SlotSetting.RestartVoltage),
        ];
        MoreFields =
        [
            .. ProgramFields,
            CreateNumber(SlotSetting.ChargeEndCurrent),
            CreateNumber(SlotSetting.DischargeEndCurrent),
            CreateNumber(SlotSetting.RestAfterCharging),
            CreateNumber(SlotSetting.RestAfterDischarging),
        ];
        Fields = [.. BatteryFields, .. MoreFields, .. ProtectionFields, .. AfterChargingFields];
        Refresh();
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns what the fields show. Only useful if it is valid.</summary>
    internal Preset CreatePreset()
    {
        var settings = Wanted;

        // Looking at a preset in another unit must not change it, not even by rounding.
        if (Original is { } original && original.Settings.ConvertTo(settings.TemperatureUnit).CutTemperature == settings.CutTemperature)
        {
            settings = settings with
            {
                CutTemperature = original.Settings.CutTemperature,
                TemperatureUnit = original.Settings.TemperatureUnit,
            };
        }

        return new Preset(_name.Trim(), _capacity, settings);
    }

    internal void Save()
    {
        if (!IsValid || !HasChanges)
        {
            return;
        }

        var old = Original;
        var preset = CreatePreset();
        var unit = _draft.TemperatureUnit;

        // First, because the list looks for the editor of the new preset as soon as it is saved.
        Original = preset;
        Reset(unit);

        if (old is null)
        {
            _presets.Add(preset);
        }
        else
        {
            _presets.Replace(old, preset);
        }
    }

    /// <summary>Goes back to the saved preset. A new one has to be removed instead.</summary>
    internal void Discard() => Reset(_draft.TemperatureUnit);

    /// <summary>Shows the temperature in this unit, unless the user is just changing something.</summary>
    internal void ChangeUnit(TemperatureUnit unit)
    {
        if (unit == _draft.TemperatureUnit || HasFieldErrors || (Original is not null && HasChanges))
        {
            return;
        }

        Load((Original?.Settings ?? Wanted).ConvertTo(unit));
        ForgetInputs();
    }

    internal void Refresh()
    {
        foreach (var field in Fields)
        {
            field.Refresh();
        }

        // Otherwise, nobody would find the reason why the preset cannot be saved.
        if (MoreFields.Any(x => x is { IsImportant: false, Error: not null }))
        {
            IsMoreOpen = true;
        }

        RaiseAllChanged();
    }

    /// <summary>Shows all numbers in the format of the current language again.</summary>
    internal void ForgetInputs()
    {
        foreach (var field in Fields)
        {
            field.ForgetInput();
        }

        _capacityInput = null;
        Refresh();
    }

    #endregion

    #region Private Methods

    private void Load(SlotSettings settings)
    {
        _draft.Discard();
        _draft.Load(new Dictionary<int, SlotSettings> { [DraftSlot] = settings });
    }

    private void Reset(TemperatureUnit unit)
    {
        if (Original is not { } preset)
        {
            return;
        }

        _name = preset.Name;
        _capacity = preset.NominalCapacityMah;
        Load(preset.Settings.ConvertTo(unit));
        ForgetInputs();
    }

    private NumberField CreateNumber(SlotSetting setting) => new(setting, _draft, _localizer, canEdit: true, OnFieldChanged) { ShowsRange = true };

    private ChoiceField CreateChoice(SlotSetting setting) => new(setting, _draft, _localizer, canEdit: true, OnFieldChanged);

    private void OnFieldChanged()
    {
        // Nothing was saved before, so there is no old value to compare with.
        if (Original is null)
        {
            Load(Wanted);
        }

        OnChanged();
    }

    private void OnChanged()
    {
        Refresh();
        _changed();
    }

    #endregion
}
