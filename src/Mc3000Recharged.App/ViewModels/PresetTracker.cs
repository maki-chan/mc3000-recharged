using System.Diagnostics;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// Finds out which slots have exactly the settings of a preset, and shows its name on their cards. The live data only contain a small
/// part of the settings, so it regularly reads all of them, but only if there are presets. This never writes anything, and the settings
/// do not count as seen by the user.
/// </summary>
internal sealed class PresetTracker
{
    #region Constants

    private const string NameSeparator = ", ";

    #endregion

    #region Fields

    private static readonly TimeSpan DefaultCheckInterval = TimeSpan.FromSeconds(3);

    private readonly ChargerMonitor _monitor;
    private readonly PresetService _presets;
    private readonly Localizer _localizer;
    private readonly IReadOnlyList<SlotViewModel> _slots;
    private readonly ProgramControlViewModel _programControl;

    /// <summary>The latest settings of each slot. Null if they are not known.</summary>
    private readonly SlotSettings?[] _settings;

    /// <summary>When the settings of each slot were last read. Null if this has to happen as soon as possible.</summary>
    private readonly long?[] _checkedAt;

    private bool _isReading;

    #endregion

    #region Events

    /// <summary>Raised if a preset may be used in other slots than before.</summary>
    internal event EventHandler? Changed;

    #endregion

    #region Properties

    /// <summary>How often the settings of each slot are read. Only tests set it.</summary>
    internal TimeSpan CheckInterval { get; set; } = DefaultCheckInterval;

    #endregion

    #region Constructors

    internal PresetTracker(
        ChargerMonitor monitor,
        PresetService presets,
        Localizer localizer,
        IReadOnlyList<SlotViewModel> slots,
        ProgramControlViewModel programControl)
    {
        _monitor = monitor;
        _presets = presets;
        _localizer = localizer;
        _slots = slots;
        _programControl = programControl;
        _settings = new SlotSettings?[slots.Count];
        _checkedAt = new long?[slots.Count];
        var programs = slots.Select(slot => slot.Program).ToArray();

        monitor.SettingsReceived += (_, e) => OnSettingsReceived(e.Slot, e.Settings);
        monitor.StateChanged += (_, _) => Forget();
        monitor.ReadingReceived += (_, reading) =>
        {
            // Someone has chosen another program at the charger.
            if (programs[reading.Slot] != _slots[reading.Slot].Program)
            {
                programs[reading.Slot] = _slots[reading.Slot].Program;
                _checkedAt[reading.Slot] = null;
            }

            CheckAsync(reading.Slot).EndAppOnError();
        };
        presets.Changed += (_, _) => Refresh();
        localizer.LanguageChanged += (_, _) => Refresh();
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns the slots that have exactly the settings of this preset.</summary>
    internal IReadOnlyList<int> FindSlots(Preset preset)
    {
        return [.. Enumerable.Range(0, _settings.Length).Where(slot => _settings[slot] is { } settings && preset.Matches(settings))];
    }

    #endregion

    #region Private Methods

    private async Task CheckAsync(int slot)
    {
        var isDue = _checkedAt[slot] is not { } checkedAt || Stopwatch.GetElapsedTime(checkedAt) >= CheckInterval;

        // After a start, the charger hardly answers.
        if (!isDue || _isReading || _presets.Presets.Count == 0 || _programControl.IsWaiting || _monitor.State != ConnectionState.Connected)
        {
            return;
        }

        _isReading = true;

        try
        {
            await _monitor.ReadSettingsAsync(slot);
        }
        catch (ChargerException)
        {
            // The next reading tries it again.
        }
        finally
        {
            _isReading = false;
        }
    }

    private void OnSettingsReceived(int slot, SlotSettings? settings)
    {
        _checkedAt[slot] = settings is null ? null : Stopwatch.GetTimestamp();

        if (_settings[slot] != settings)
        {
            _settings[slot] = settings;
            Refresh();
        }
    }

    /// <summary>Without a connection, the settings can change unnoticed, or the next charger is another one.</summary>
    private void Forget()
    {
        Array.Clear(_settings);
        Array.Clear(_checkedAt);
        Refresh();
    }

    private void Refresh()
    {
        var presets = _presets.Sort(_localizer.Culture);

        foreach (var (index, slot) in _slots.Index())
        {
            // Several presets can have the same settings.
            var names = _settings[index] is { } settings ? presets.Where(preset => preset.Matches(settings)).Select(preset => preset.Name) : [];
            slot.PresetName = string.Join(NameSeparator, names) is { Length: > 0 } text ? text : null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
