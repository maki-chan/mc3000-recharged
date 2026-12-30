using System.Collections.ObjectModel;
using System.Diagnostics;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// The sidebar with the settings of the selected slots. Changes are only written when the user asks for it, and only if the
/// connection allows it.
/// </summary>
internal sealed class SlotSettingsViewModel : ObservableObject
{
    #region Constants

    private const int SlotsCalledBoth = 2;

    #endregion

    #region Fields

    /// <summary>
    /// How often each selected slot is checked for settings that were changed at the charger. The live data only show another battery
    /// type, mode or temperature unit.
    /// </summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    private readonly ChargerMonitor _monitor;
    private readonly Localizer _localizer;
    private readonly PresetService _presets;
    private readonly IReadOnlyList<SlotViewModel> _slots;
    private readonly SettingsWriter _writer;
    private readonly SettingsDraft _draft = new();
    private readonly IReadOnlyList<SettingField> _fields;

    /// <summary>What each slot was set to at its last reading.</summary>
    private readonly (BatteryType Type, ChargeMode Mode, TemperatureUnit Unit)?[] _programs;

    /// <summary>When each slot was last checked for changed settings.</summary>
    private readonly long[] _checkedAt;

    /// <summary>Counts the attempts to read the settings, so that only the latest one has an effect.</summary>
    private int _loadCount;

    /// <summary>True until the settings are shown that the user has asked for.</summary>
    private bool _isLoadRequested;

    private bool _isLoading;
    private bool _isWriting;
    private bool _isWritten;

    /// <summary>True if the sidebar was open before the selection changed.</summary>
    private bool _wasOpen;

    /// <summary>True while the last selection is restored.</summary>
    private bool _keepsChanges;

    /// <summary>True if the sidebar had any content when it was hidden, and if the user has not removed the selection since then.</summary>
    private bool _wasOpenBeforeHiding;

    /// <summary>The last attempt to write, if it did not work.</summary>
    private WriteResult? _failure;

    /// <summary>The preset that the user has chosen last. It only matters if several presets have the same settings.</summary>
    private Preset? _chosenPreset;

    /// <summary>True for a moment while the options of the combo box are replaced.</summary>
    private bool _isSelectionHidden;

    #endregion

    #region Events

    internal event EventHandler? HiddenChanged;

    /// <summary>Raised if the user wants to save these settings as a preset.</summary>
    internal event EventHandler<SlotSettings>? SavePresetRequested;

    #endregion

    #region Properties

    public ProgramControlViewModel ProgramControl { get; }

    public bool IsOpen => Selection.Count > 0;

    public string? Title => Selection.Count > 0 ? _localizer.NameSlots(Selection) : null;

    /// <summary>Which slots a change applies to. Null if nothing can be changed.</summary>
    public string? Scope
    {
        get
        {
            if (!CanEdit)
            {
                return null;
            }

            return Selection.Count switch
            {
                1 => _localizer[TextKey.AppliesToOne],
                SlotsCalledBoth => _localizer[TextKey.AppliesToBoth],
                var count => _localizer.Format(TextKey.AppliesToAll, count),
            };
        }
    }

    /// <summary>
    /// The presets by name. Always the same collection, because a combo box can show a wrong selection after its options were replaced.
    /// </summary>
    public ObservableCollection<Preset> Presets { get; } = [];

    /// <summary>
    /// The preset that all fields agree with. Null if there is none, for example after another value was entered. Choosing one only fills
    /// the fields, and nothing is written yet.
    /// </summary>
    public Preset? SelectedPreset
    {
        get => _isSelectionHidden ? null : FindPreset();
        set
        {
            // Null only means that the list has changed.
            if (value is null || !CanChoosePreset || value == SelectedPreset)
            {
                return;
            }

            _chosenPreset = value;
            ForgetResult();
            _draft.ChangeAll(value.Settings);
            ForgetInputs();
        }
    }

    public bool CanChoosePreset => CanEdit && IsReady && HasSettings && Presets.Count > 0 && Enum.IsDefined(_draft.TemperatureUnit);

    public string PresetPlaceholder => _localizer[Presets.Count > 0 ? TextKey.ChoosePreset : TextKey.NoPresets];

    /// <summary>Also possible if the charger can only be read, because this changes nothing in the charger.</summary>
    public bool CanSaveAsPreset => IsReady && HasSettings && SavePresetExplanation is null;

    /// <summary>Why the settings cannot be saved as a preset. Null if they can.</summary>
    public string? SavePresetExplanation
    {
        get
        {
            if (HasInvalidValues)
            {
                return _localizer[TextKey.InvalidTitle];
            }

            return _draft.Wanted.Select(slot => slot.Settings).Distinct().Skip(1).Any() ? _localizer[TextKey.PresetNeedsSameSettings] : null;
        }
    }

    public Command SaveAsPresetCommand { get; }

    public IReadOnlyList<SettingField> BatteryFields { get; }

    public IReadOnlyList<SettingField> ProgramFields { get; }

    public IReadOnlyList<SettingField> ProtectionFields { get; }

    /// <summary>Also contains the fields of the program, because those that are not important now are shown here.</summary>
    public IReadOnlyList<SettingField> MoreFields { get; }

    public bool IsMoreOpen
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>False if the settings of this charger can only be read.</summary>
    public bool CanEdit => _monitor.CanWrite;

    public bool IsReady => !_isLoading && !_isWriting;

    /// <summary>False until the settings were read for the first time.</summary>
    public bool HasSettings => _draft.Originals.Count > 0 && !HasLoadFailed;

    public bool HasLoadFailed { get; private set; }

    public FooterKind FooterKind
    {
        get
        {
            if (!CanEdit)
            {
                return FooterKind.ReadOnly;
            }

            if (IsWriteConfirmed)
            {
                return FooterKind.Success;
            }

            return _failure is not null || HasInvalidValues || UnsupportedSlots.Count > 0 ? FooterKind.Warning : FooterKind.Information;
        }
    }

    public string? FooterTitle => GetFooter().Title;

    public string? FooterText => GetFooter().Text;

    /// <summary>One line for each value that the charger has not stored as it was written. Null if there is none.</summary>
    public string? FooterDetails => _failure?.DescribeDeviations(_fields);

    public string WriteText => Selection.Count == 1
        ? _localizer.Format(TextKey.WriteToSlot, Selection[0] + 1)
        : _localizer.Format(TextKey.WriteToSlots, Selection.Count);

    public bool CanWrite => CanEdit
        && IsReady
        && HasSettings
        && _monitor.State == ConnectionState.Connected
        && _draft.ChangeCount > 0
        && !HasInvalidValues
        && UnsupportedSlots.Count == 0
        && RunningSlots.Count == 0;

    public bool CanDiscard => IsReady && (_draft.ChangeCount > 0 || HasInvalidValues);

    /// <summary>True after the settings were written, if no other slot is running.</summary>
    public bool IsStartOffered => IsWriteConfirmed && !ProgramControl.IsRunning;

    /// <summary>True if there are buttons to write and to discard.</summary>
    public bool IsWriteOffered => CanEdit && !IsStartOffered;

    public Command CloseCommand { get; }

    public Command RetryCommand { get; }

    public Command DiscardCommand { get; }

    public Command WriteCommand { get; }

    /// <summary>
    /// True after the settings were written and read back, until they are changed or the slots are running. Other slots may be
    /// running all the time and do not matter.
    /// </summary>
    private bool IsWriteConfirmed => _isWritten && _draft.ChangeCount == 0 && !HasInvalidValues && RunningSlots.Count == 0;

    /// <summary>
    /// True if the sidebar is closed although slots are selected. It behaves as if there was no selection then: settings that the user
    /// cannot see must not count as known before a start. Changes that were not written yet are kept.
    /// </summary>
    internal bool IsHidden
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            if (value)
            {
                _wasOpenBeforeHiding = IsOpen;
            }

            field = value;
            _keepsChanges = _wasOpenBeforeHiding;
            OnSelectionChanged();
            _keepsChanges = false;
            HiddenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>True if closing the sidebar only hides it, instead of removing the selection.</summary>
    internal bool KeepsSelection { get; set; }

    /// <summary>The slots whose settings are visible.</summary>
    private IReadOnlyList<int> Selection => IsHidden ? [] : FindSlots(slot => _slots[slot].IsSelected);

    private IReadOnlyList<int> RunningSlots => [.. Selection.Where(slot => _slots[slot].IsRunning)];

    /// <summary>The library does not write to slots with these battery types, not even to change the type.</summary>
    private IReadOnlyList<int> UnsupportedSlots =>
        FindSlots(slot => _draft.Originals.TryGetValue(slot, out var settings) && !SettingsValidator.IsWritable(settings.BatteryType));

    /// <summary>The last check is the one that decides before writing, so nothing is offered that it would refuse.</summary>
    private bool HasInvalidValues => _fields.Any(x => x.Error is not null)
        || _draft.Wanted.Any(slot => SettingsValidator.Validate(slot.Settings).Count > 0);

    #endregion

    #region Constructors

    internal SlotSettingsViewModel(
        ChargerMonitor monitor,
        Localizer localizer,
        PresetService presets,
        IReadOnlyList<SlotViewModel> slots,
        ProgramControlViewModel programControl,
        SettingsWriter writer)
    {
        _monitor = monitor;
        _localizer = localizer;
        _presets = presets;
        _slots = slots;
        _writer = writer;
        _programs = [.. slots.Select(slot => slot.Program)];
        _checkedAt = new long[slots.Count];
        ProgramControl = programControl;
        CloseCommand = new Command(Close);
        RetryCommand = new Command(() => LoadAsync(isRequested: true));
        DiscardCommand = new Command(Discard);
        WriteCommand = new Command(WriteAsync);
        SaveAsPresetCommand = new Command(SaveAsPreset);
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
            CreateNumber(SlotSetting.TrickleCurrent),
        ];
        ProtectionFields = [CreateNumber(SlotSetting.CutOffTemperature), CreateNumber(SlotSetting.TimeLimit)];
        MoreFields =
        [
            .. ProgramFields,
            CreateNumber(SlotSetting.ChargeEndCurrent),
            CreateNumber(SlotSetting.DischargeEndCurrent),
            CreateNumber(SlotSetting.RestAfterCharging),
            CreateNumber(SlotSetting.RestAfterDischarging),
            CreateChoice(SlotSetting.TrickleTime),
            CreateNumber(SlotSetting.RestartVoltage),
        ];
        _fields = [.. BatteryFields, .. MoreFields, .. ProtectionFields];

        RefreshPresets();
        presets.Changed += (_, _) => RefreshPresets();
        localizer.LanguageChanged += (_, _) =>
        {
            RefreshPresets();
            ForgetInputs();
        };
        programControl.PropertyChanged += (_, _) => OnProgramControlChanged();
        monitor.StateChanged += (_, _) => OnStateChanged();
        monitor.ReadingReceived += (_, reading) => OnReadingReceived(reading.Slot);

        foreach (var slot in slots)
        {
            slot.SelectionChanged += (_, _) => OnSelectionChanged();
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>Changes the selection, but the sidebar opens with the content that it had when it was closed.</summary>
    internal void KeepChanges(Action changeSelection)
    {
        _keepsChanges = true;
        changeSelection();
        _keepsChanges = false;
    }

    #endregion

    #region Private Methods

    private IReadOnlyList<int> FindSlots(Func<int, bool> condition) => [.. Enumerable.Range(0, _slots.Count).Where(condition)];

    /// <summary>Does not wait for the answers.</summary>
    private void Load(bool isRequested) => LoadAsync(isRequested).EndAppOnError();

    private NumberField CreateNumber(SlotSetting setting) => new(setting, _draft, _localizer, CanEdit, OnFieldChanged);

    private ChoiceField CreateChoice(SlotSetting setting) => new(setting, _draft, _localizer, CanEdit, OnFieldChanged);

    /// <summary>Returns the message for the most important reason why nothing can be written, or what would be written.</summary>
    private (string? Title, string? Text) GetFooter()
    {
        if (!CanEdit)
        {
            return (_localizer[TextKey.ReadOnlyTitle], _localizer[TextKey.ReadOnlyMessage]);
        }

        if (_failure is { } failure)
        {
            return failure.DescribeFailure(_localizer);
        }

        if (_monitor.State != ConnectionState.Connected)
        {
            return (_localizer[TextKey.ConnectionLost], _localizer[TextKey.WriteAfterConnecting]);
        }

        if (UnsupportedSlots is { Count: > 0 } unsupported)
        {
            return (_localizer[TextKey.UnsupportedTitle], _localizer.Format(TextKey.UnsupportedMessage, _localizer.NameSlots(unsupported)));
        }

        if (HasInvalidValues)
        {
            return (_localizer[TextKey.InvalidTitle], _localizer[TextKey.InvalidMessage]);
        }

        if (RunningSlots is { Count: > 0 } running)
        {
            return (_localizer[TextKey.RunningTitle], _localizer.Format(TextKey.RunningMessage, _localizer.NameSlots(running)));
        }

        return IsWriteConfirmed ? (_localizer[TextKey.WrittenTitle], ProgramControl.DescribeStart(Selection)) : (null, DescribeChanges());
    }

    private string DescribeChanges()
    {
        var count = _draft.ChangeCount;

        if (count == 0)
        {
            return _localizer[TextKey.NoChanges];
        }

        var text = count == 1 ? _localizer[TextKey.OneChange] : _localizer.Format(TextKey.ManyChanges, count);

        return _fields.Any(x => x.IsMixed) ? $"{text} {_localizer[TextKey.MixedStays]}" : text;
    }

    private void Close()
    {
        if (KeepsSelection)
        {
            IsHidden = true;

            return;
        }

        foreach (var slot in _slots)
        {
            slot.IsSelected = false;
        }
    }

    private void OnSelectionChanged()
    {
        _wasOpenBeforeHiding = _wasOpenBeforeHiding && _slots.Any(slot => slot.IsSelected);
        ForgetResult();

        // Not already when it closes, because the user may only be in the middle of a double-click.
        if (IsOpen && !_wasOpen && !_keepsChanges)
        {
            _draft.Discard();
            IsMoreOpen = false;

            foreach (var field in _fields)
            {
                field.ForgetInput();
            }
        }

        _wasOpen = IsOpen;
        Load(isRequested: true);
    }

    private void OnStateChanged()
    {
        // The settings may have changed without a connection, or belong to another charger.
        _isWritten = false;

        if (_monitor.State == ConnectionState.Connected && Selection.Count > 0)
        {
            Load(isRequested: false);
        }

        Refresh();
    }

    private void OnReadingReceived(int slot)
    {
        var program = _slots[slot].Program;

        var hasChanged = program != _programs[slot];
        _programs[slot] = program;

        // After loading and writing, the settings are current anyway. After a start, the charger hardly answers.
        if (!Selection.Contains(slot) || !IsReady)
        {
            return;
        }

        if (hasChanged)
        {
            // Someone may have chosen another program or temperature unit at the charger.
            Load(isRequested: false);
        }
        else if (!ProgramControl.IsWaiting && Stopwatch.GetElapsedTime(_checkedAt[slot]) >= CheckInterval)
        {
            CheckAsync(slot).EndAppOnError();
        }
    }

    /// <summary>
    /// Reads the settings of a slot in the background, and only loads them if they have changed. Otherwise, the fields would be locked
    /// again and again while the user enters something.
    /// </summary>
    private async Task CheckAsync(int slot)
    {
        _checkedAt[slot] = Stopwatch.GetTimestamp();
        var count = _loadCount;
        SlotSettings current;

        try
        {
            current = await _monitor.ReadSettingsAsync(slot);
        }
        catch (ChargerException)
        {
            // The next check tries it again.
            return;
        }

        if (count == _loadCount && IsReady && _draft.Originals.TryGetValue(slot, out var known) && known != current)
        {
            await LoadAsync(isRequested: false);
        }
    }

    private void OnProgramControlChanged()
    {
        if (RunningSlots.Count > 0)
        {
            _isWritten = false;
        }

        // The fields do not depend on the live data, so they do not have to be drawn again with every reading.
        RaiseChanged();
    }

    private void OnFieldChanged()
    {
        ForgetResult();
        Refresh();
    }

    private void ForgetResult()
    {
        _isWritten = false;
        _failure = null;
    }

    private void Discard()
    {
        ForgetResult();
        _draft.Discard();
        ForgetInputs();
    }

    private void SaveAsPreset()
    {
        if (CanSaveAsPreset)
        {
            SavePresetRequested?.Invoke(this, _draft.Wanted.First().Settings);
        }
    }

    private Preset? FindPreset()
    {
        if (!HasSettings || _fields.Any(x => x.Error is not null))
        {
            return null;
        }

        var matches = Presets.Where(preset => _draft.Wanted.All(slot => preset.Matches(slot.Settings))).ToArray();

        return matches.Contains(_chosenPreset) ? _chosenPreset : matches.FirstOrDefault();
    }

    private void RefreshPresets()
    {
        // The combo box forgets its selection if the selected option moves, so it has to be told again.
        if (Presets.Synchronize(_presets.Sort(_localizer.Culture)))
        {
            _isSelectionHidden = true;
            RaiseChanged(nameof(SelectedPreset));
            _isSelectionHidden = false;
        }

        RaiseChanged();
    }

    /// <summary>Shows the values of the draft in all fields, in the current language.</summary>
    private void ForgetInputs()
    {
        foreach (var field in _fields)
        {
            field.ForgetInput();
        }

        Refresh();
    }

    private void Refresh()
    {
        if (!IsOpen)
        {
            RaiseChanged();

            return;
        }

        foreach (var field in _fields)
        {
            field.Refresh();
        }

        // Otherwise, nobody would find the reason why nothing can be written.
        if (MoreFields.Any(x => x is { IsImportant: false, Error: not null }))
        {
            IsMoreOpen = true;
        }

        RaiseChanged();
    }

    /// <summary>Without a selection, the sidebar keeps its last content, because the user can still see it while it slides out.</summary>
    private void RaiseChanged()
    {
        if (IsOpen)
        {
            RaiseAllChanged();
        }
        else
        {
            RaiseChanged(nameof(IsOpen));
        }
    }

    /// <summary>Reads the settings of the selected slots. Changes that were not written yet are kept.</summary>
    /// <param name="isRequested">
    /// False if the app reads them by itself. The user may not notice the new values then, so the slots do not start with them.
    /// </param>
    private async Task LoadAsync(bool isRequested)
    {
        var count = ++_loadCount;
        _isLoadRequested |= isRequested;
        _isLoading = true;
        Refresh();
        var settings = new Dictionary<int, SlotSettings>();
        var hasFailed = false;

        try
        {
            foreach (var slot in Selection)
            {
                settings.Add(slot, await _monitor.ReadSettingsAsync(slot));
            }
        }
        catch (ChargerException)
        {
            hasFailed = true;
        }

        // The selection has changed in the meantime.
        if (count != _loadCount)
        {
            return;
        }

        _isLoading = false;
        HasLoadFailed = hasFailed;

        if (!hasFailed)
        {
            var unit = _draft.TemperatureUnit;
            _draft.Load(settings);

            // The live data can still have the old unit. Otherwise, the slots would count as reset again after the user has seen them.
            foreach (var current in settings.Values)
            {
                ProgramControl.CheckTemperatureUnit(current.TemperatureUnit);
            }

            UpdateExpectations(settings);

            // The changes were dropped, so the entered texts must not stay either.
            if (_draft.TemperatureUnit != unit)
            {
                ForgetInputs();
            }
        }

        Refresh();
    }

    /// <summary>Remembers which settings the user knows now, and withdraws the confirmation if the slots have other ones.</summary>
    private void UpdateExpectations(Dictionary<int, SlotSettings> settings)
    {
        if (_isLoadRequested)
        {
            _isLoadRequested = false;

            foreach (var (slot, current) in settings)
            {
                ProgramControl.Expect(slot, current);
            }
        }

        _isWritten = _isWritten && settings.All(slot => ProgramControl.IsExpected(slot.Key, slot.Value));
    }

    private async Task WriteAsync()
    {
        if (!CanWrite)
        {
            return;
        }

        _isWriting = true;
        ForgetResult();
        Refresh();

        // The selection and the draft can change while the settings are being written.
        var selection = Selection;
        var slots = _draft.Originals.ToDictionary(slot => slot.Key, slot => (Expected: slot.Value, Wanted: _draft.Apply(slot.Value)));
        var result = await _writer.WriteAsync([.. slots.Keys.Order()], slot => Task.FromResult(slots[slot]));
        _isWriting = false;

        if (result.IsSuccess)
        {
            _isWritten = Selection.SequenceEqual(selection);
            _draft.Discard();
        }
        else
        {
            _failure = result;
        }

        await LoadAsync(isRequested: false);

        if (result.IsSuccess)
        {
            ForgetInputs();
        }
    }

    #endregion
}
