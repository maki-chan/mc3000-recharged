using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App;

/// <summary>Creates the parts of the app that live as long as the app, and passes changed settings on to them.</summary>
internal sealed class AppSession
{
    #region Properties

    internal SettingsService Settings { get; }

    /// <summary>Not a part of the settings, so that resetting them never deletes a preset.</summary>
    internal PresetService Presets { get; }

    internal Localizer Localizer { get; }

    internal ChargerMonitor Monitor { get; }

    internal Recorder Recorder { get; }

    internal MainViewModel MainViewModel { get; }

    /// <summary>Limits the memory for the readings of all slots.</summary>
    internal HistoryLimiter HistoryLimiter { get; }

    #endregion

    #region Constructors

    internal AppSession(SettingsStore settings, PresetStore presets, RecordingStore recordings, IChargerConnector connector)
    {
        Settings = new SettingsService(settings);
        Presets = new PresetService(presets);
        Localizer = new Localizer(Settings.Current.Language);
        Monitor = new ChargerMonitor(connector, Settings.Current.PollingRate);

        // After a start, the charger hardly answers. The main view model exists before the first reading.
        Recorder = new Recorder(
            Monitor, Presets, Localizer, recordings, () => MainViewModel is { Monitor.ProgramControl.IsWaiting: false });
        MainViewModel = new MainViewModel(Settings, Presets, Localizer, Monitor, Recorder);
        HistoryLimiter = new HistoryLimiter([.. MainViewModel.Monitor.Slots.Select(slot => slot.Readings)], Settings.Current.ChartMemory.Bytes);
        Settings.Changed += OnSettingsChanged;
    }

    #endregion

    #region Private Methods

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Localizer.Language = Settings.Current.Language;
        Monitor.PollingRate = Settings.Current.PollingRate;
        HistoryLimiter.MaximumBytes = Settings.Current.ChartMemory.Bytes;
    }

    #endregion
}
