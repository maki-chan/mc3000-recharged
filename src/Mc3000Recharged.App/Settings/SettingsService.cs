namespace Mc3000Recharged.App.Settings;

/// <summary>Holds the current settings and saves every change at once.</summary>
internal sealed class SettingsService
{
    #region Fields

    private readonly SettingsStore _store;

    #endregion

    #region Events

    internal event EventHandler? Changed;

    #endregion

    #region Properties

    internal AppSettings Current { get; private set; }

    /// <summary>True if the last change could not be saved. It applies until the app ends.</summary>
    internal bool HasSaveFailed { get; private set; }

    #endregion

    #region Constructors

    internal SettingsService(SettingsStore store)
    {
        _store = store;
        Current = store.Load();
    }

    #endregion

    #region Internal Methods

    internal void Change(Func<AppSettings, AppSettings> change)
    {
        var settings = change(Current);

        if (settings == Current)
        {
            return;
        }

        Current = settings;
        HasSaveFailed = !_store.TrySave(settings);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
