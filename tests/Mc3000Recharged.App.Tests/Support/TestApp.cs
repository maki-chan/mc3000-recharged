using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>Runs tests on the thread of a user interface without real windows. All tests share it, one at a time.</summary>
internal static class TestApp
{
    #region Constants

    private const int WaitMs = 20;

    #endregion

    #region Fields

    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly Lazy<HeadlessUnitTestSession> Session = new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));

    #endregion

    #region Public Methods

    /// <summary>Found by its name.</summary>
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<RechargedApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont();
    }

    #endregion

    #region Internal Methods

    internal static Task RunAsync(Func<Task> test)
    {
        return Session.Value.Dispatch(
            async () =>
            {
                await test();

                return true;
            },
            CancellationToken.None);
    }

    /// <summary>Waits without blocking the user interface.</summary>
    internal static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);

        while (!condition())
        {
            await Task.Delay(WaitMs, timeout.Token);
        }

        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
