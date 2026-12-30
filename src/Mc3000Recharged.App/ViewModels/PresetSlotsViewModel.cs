using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// The dialog that writes a preset to one or more slots. The same rules apply as in the sidebar of the monitor: nothing is written to a
/// running slot, to a charger that can only be read, or outside of the limits.
/// </summary>
internal sealed class PresetSlotsViewModel : ObservableObject
{
    #region Fields

    private readonly ChargerMonitor _monitor;
    private readonly Localizer _localizer;
    private readonly ProgramControlViewModel _programControl;
    private readonly SettingsWriter _writer;
    private Preset? _preset;
    private IReadOnlyList<SettingField> _fields = [];
    private bool _isWriting;

    /// <summary>The last attempt to write. Null if the user has changed the selection since then.</summary>
    private WriteResult? _result;

    #endregion

    #region Properties

    public bool IsOpen => _preset is not null;

    public string Title => _localizer.Format(TextKey.UsePresetTitle, _preset?.Name ?? "");

    public string Summary => _preset is { } preset ? _localizer.Summarize(preset.Settings) : "";

    public IReadOnlyList<SlotOption> Slots { get; }

    public bool CanWrite => IsReady && Selection.Count > 0;

    public string WriteText => Selection.Count switch
    {
        0 => _localizer[TextKey.WriteToSelectedSlots],
        1 => _localizer.Format(TextKey.WriteToSlot, Selection[0] + 1),
        var count => _localizer.Format(TextKey.WriteToSlots, count),
    };

    public FooterKind FooterKind
    {
        get
        {
            if (!_monitor.CanWrite)
            {
                return FooterKind.ReadOnly;
            }

            if (IsWritten)
            {
                return FooterKind.Success;
            }

            return _result is { IsSuccess: false } || _monitor.State != ConnectionState.Connected ? FooterKind.Warning : FooterKind.Information;
        }
    }

    public string? FooterTitle => GetFooter().Title;

    public string FooterText => GetFooter().Text;

    public string? FooterDetails => _result?.DescribeDeviations(_fields);

    public Command WriteCommand { get; }

    public Command CloseCommand { get; }

    private bool IsReady => IsOpen && !_isWriting && _monitor is { CanWrite: true, State: ConnectionState.Connected };

    /// <summary>True after the settings were written and read back, until the slots are running or the connection is lost.</summary>
    private bool IsWritten => _result is { IsSuccess: true } && Selection.Count > 0;

    private IReadOnlyList<int> Selection => [.. Slots.Index().Where(slot => slot.Item.IsSelected).Select(slot => slot.Index)];

    #endregion

    #region Constructors

    internal PresetSlotsViewModel(ChargerMonitor monitor, Localizer localizer, MonitorViewModel overview)
    {
        _monitor = monitor;
        _localizer = localizer;
        _programControl = overview.ProgramControl;
        _writer = overview.SettingsWriter;
        Slots = [.. overview.Slots.Select(slot => new SlotOption(slot, () => IsReady && IsWritable(slot), () => DescribeSlot(slot), OnSelectionChanged))];
        WriteCommand = new Command(WriteAsync);
        CloseCommand = new Command(Close);

        localizer.LanguageChanged += (_, _) => Refresh();
        monitor.StateChanged += (_, _) => Refresh();
        monitor.ReadingReceived += (_, _) => Refresh();
    }

    #endregion

    #region Internal Methods

    /// <param name="preset">A saved preset, which is always allowed for the charger.</param>
    /// <param name="fields">Describe the settings that the charger has not stored correctly.</param>
    internal void Open(Preset preset, IReadOnlyList<SettingField> fields)
    {
        _preset = preset;
        _fields = fields;
        _result = null;

        foreach (var slot in Slots)
        {
            slot.Clear();
        }

        Refresh();
    }

    #endregion

    #region Private Methods

    private static bool IsWritable(SlotViewModel slot)
    {
        return !slot.IsRunning && slot.Program is { } program && SettingsValidator.IsWritable(program.Type);
    }

    private string DescribeSlot(SlotViewModel slot)
    {
        if (slot.Program is not { } program)
        {
            return slot.Status;
        }

        if (slot.IsRunning)
        {
            return _localizer.Format(TextKey.SlotIsRunning, slot.Status);
        }

        return SettingsValidator.IsWritable(program.Type) ? slot.PresetName ?? slot.Battery : _localizer[TextKey.UnsupportedTitle];
    }

    private (string? Title, string Text) GetFooter()
    {
        if (!_monitor.CanWrite)
        {
            return (_localizer[TextKey.ReadOnlyTitle], _localizer[TextKey.ReadOnlyMessage]);
        }

        if (_result is { IsSuccess: false } failure)
        {
            return failure.DescribeFailure(_localizer);
        }

        if (_monitor.State != ConnectionState.Connected)
        {
            return (_localizer[TextKey.ConnectionLost], _localizer[TextKey.WriteAfterConnecting]);
        }

        return IsWritten
            ? (_localizer[TextKey.WrittenTitle], _programControl.DescribeStart(Selection))
            : (null, _localizer[TextKey.UsePresetHint]);
    }

    private void OnSelectionChanged()
    {
        _result = null;
        Refresh();
    }

    /// <summary>Not while the settings are being written, because nobody would see the result.</summary>
    private void Close()
    {
        if (!_isWriting)
        {
            _preset = null;
            Refresh();
        }
    }

    private async Task WriteAsync()
    {
        if (!CanWrite || _preset is not { } preset)
        {
            return;
        }

        var selection = Selection;
        _result = null;
        _isWriting = true;
        RaiseAllChanged();
        var result = await _writer.WriteAsync(selection, slot => PrepareAsync(slot, preset));
        _isWriting = false;
        _result = result;
        Refresh();
    }

    /// <summary>Everything in the slot is replaced, so its old settings only decide on the temperature unit.</summary>
    private async Task<(SlotSettings Expected, SlotSettings Wanted)> PrepareAsync(int slot, Preset preset)
    {
        var current = await _monitor.ReadSettingsAsync(slot);

        return Enum.IsDefined(current.TemperatureUnit)
            ? (current, preset.Settings.ConvertTo(current.TemperatureUnit))
            : throw new SettingsRejectedException([$"The temperature unit {current.TemperatureUnit} is unknown."]);
    }

    private void Refresh()
    {
        // During a write, the slots cannot be selected, but the selection must come back afterwards.
        if (!_isWriting)
        {
            foreach (var slot in Slots)
            {
                slot.Refresh();
            }
        }

        RaiseAllChanged();
    }

    #endregion
}
