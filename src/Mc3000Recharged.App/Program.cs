using Avalonia;

namespace Mc3000Recharged.App;

internal static class Program
{
    #region Public Methods

    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>The previewers of the editors also call this method, so its name must stay as it is.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<RechargedApp>().UsePlatformDetect().WithInterFont().LogToTrace();

    #endregion
}
