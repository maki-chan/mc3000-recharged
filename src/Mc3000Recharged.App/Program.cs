using Avalonia;

namespace Mc3000Recharged.App;

internal static class Program
{
    #region Public Methods

    [STAThread]
    public static int Main(string[] args)
    {
        // Before anything else, so that a second instance never gets as far as the charger or the files of the first one.
        using var instance = SingleInstance.Start(SingleInstance.DefaultFile, SingleInstance.DefaultPatience);

        return BuildAvaloniaApp(instance.IsFirst).StartWithClassicDesktopLifetime(args);
    }

    /// <summary>The previewers of the editors also call this method, so its name must stay as it is.</summary>
    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(isFirstInstance: true);

    #endregion

    #region Private Methods

    private static AppBuilder BuildAvaloniaApp(bool isFirstInstance)
    {
        return AppBuilder.Configure(() => new RechargedApp { IsFirstInstance = isFirstInstance }).UsePlatformDetect().WithInterFont().LogToTrace();
    }

    #endregion
}
