using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Views;

namespace Mc3000Recharged.App;

internal sealed class RechargedApp : Application
{
    #region Fields

    private ResourceDictionary? _texts;

    #endregion

    #region Public Methods

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // The previewers and the tests have no such lifetime. They must not read the settings of the user or connect.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Start(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    #endregion

    #region Internal Methods

    /// <summary>Applies the theme and the language of the session, now and whenever they change.</summary>
    internal void Attach(AppSession session)
    {
        ApplyTheme(session.Settings.Current.Theme);
        ApplyTexts(session);
        session.Settings.Changed += (_, _) => ApplyTheme(session.Settings.Current.Theme);
        session.Localizer.LanguageChanged += (_, _) => ApplyTexts(session);
    }

    #endregion

    #region Private Methods

    private void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var session = new AppSession(new SettingsStore(SettingsStore.DefaultFile), AppOptions.Parse(desktop.Args ?? []).CreateConnector());
        Attach(session);
        desktop.MainWindow = new MainWindow { DataContext = session.MainViewModel };

        // Not disposed on purpose: the monitor may still use the token while the process is ending.
        var stop = new CancellationTokenSource();
        desktop.Exit += (_, _) => stop.Cancel();

        // An unexpected error must end the app. Otherwise it would go on showing values that are no longer updated.
        _ = session.Monitor.RunAsync(stop.Token).ContinueWith(
            task => Dispatcher.UIThread.Post(() => ExceptionDispatchInfo.Throw(task.Exception?.InnerException ?? new InvalidOperationException())),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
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

    private void ApplyTexts(AppSession session)
    {
        if (_texts is not null)
        {
            Resources.MergedDictionaries.Remove(_texts);
        }

        _texts = session.Localizer.CreateResources();
        Resources.MergedDictionaries.Add(_texts);
    }

    #endregion
}
