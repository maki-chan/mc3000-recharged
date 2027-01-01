using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Views;

namespace Mc3000Recharged.App;

internal sealed class RechargedApp : Application
{
    #region Fields

    private ResourceDictionary? _texts;

    #endregion

    #region Properties

    /// <summary>False if the app is already open. Then, this process only says so.</summary>
    internal bool IsFirstInstance { get; init; } = true;

    #endregion

    #region Public Methods

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // The previewers and the tests have no such lifetime. They must not read the settings of the user or connect.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (IsFirstInstance)
            {
                Start(desktop);
            }
            else
            {
                desktop.MainWindow = CreateAlreadyOpenWindow(new SettingsStore(SettingsStore.DefaultFile));
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    #endregion

    #region Internal Methods

    /// <summary>Applies the theme and the language of the session, now and whenever they change.</summary>
    internal void Attach(AppSession session)
    {
        ApplyTheme(session.Settings.Current.Theme);
        ApplyTexts(session.Localizer);
        session.Settings.Changed += (_, _) => ApplyTheme(session.Settings.Current.Theme);
        session.Localizer.LanguageChanged += (_, _) => ApplyTexts(session.Localizer);
    }

    /// <summary>Creates the only window of a second instance. Reads the language and the theme, and never writes anything.</summary>
    internal AlreadyOpenWindow CreateAlreadyOpenWindow(SettingsStore store)
    {
        var settings = store.Peek();
        ApplyTheme(settings.Theme);
        ApplyTexts(new Localizer(settings.Language));

        return new AlreadyOpenWindow();
    }

    #endregion

    #region Private Methods

    private void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var connector = AppOptions.Parse(desktop.Args ?? []).CreateConnector();
        var session = new AppSession(
            new SettingsStore(SettingsStore.DefaultFile),
            new PresetStore(PresetStore.DefaultFile),
            new RecordingStore(RecordingStore.GetDefaultFile(connector.IsSimulated)),
            connector);
        Attach(session);
        desktop.MainWindow = new MainWindow { DataContext = session.MainViewModel };

        // Not disposed on purpose: the monitor may still use the token while the process is ending.
        var stop = new CancellationTokenSource();
        desktop.Exit += (_, _) =>
        {
            stop.Cancel();
            session.Recorder.Close();
        };

        session.Recorder.RunAsync(stop.Token).EndAppOnError();
        session.Monitor.RunAsync(stop.Token).EndAppOnError();
    }

    private void ApplyTheme(AppTheme theme)
    {
        RequestedThemeVariant = theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    private void ApplyTexts(Localizer localizer)
    {
        if (_texts is not null)
        {
            Resources.MergedDictionaries.Remove(_texts);
        }

        _texts = localizer.CreateResources();
        Resources.MergedDictionaries.Add(_texts);
    }

    #endregion
}
