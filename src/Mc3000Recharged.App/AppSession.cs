using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App;

/// <summary>Creates the parts of the app that live as long as the app, and passes changed settings on to them.</summary>
internal sealed class AppSession
{
    #region Properties

    internal SettingsService Settings { get; }

    internal Localizer Localizer { get; }

    internal ChargerMonitor Monitor { get; }

    internal MainViewModel MainViewModel { get; }

    #endregion

    #region Constructors

    internal AppSession(SettingsStore store, IChargerConnector? connector)
    {
        Settings = new SettingsService(store);
        Localizer = new Localizer(Settings.Current.Language);
        Monitor = new ChargerMonitor(connector, Settings.Current.PollingRate);
        MainViewModel = new MainViewModel(Settings, Localizer, Monitor);
        Settings.Changed += OnSettingsChanged;
    }

    #endregion

    #region Private Methods

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Localizer.Language = Settings.Current.Language;
        Monitor.PollingRate = Settings.Current.PollingRate;
    }

    #endregion
}
