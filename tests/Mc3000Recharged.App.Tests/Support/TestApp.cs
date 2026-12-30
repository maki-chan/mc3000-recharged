using Avalonia;
using Avalonia.Controls.Platform;
using Avalonia.Headless;
using Avalonia.Platform;
using Avalonia.Threading;
using Mc3000Recharged.App.Controls;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>Runs tests on the thread of a user interface without real windows. All tests share it, one at a time.</summary>
internal static class TestApp
{
    #region Constants

    private const int WaitMs = 20;

    #endregion

    #region Fields

    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The file dialogs. Each test has to set the choice that it needs.</summary>
    internal static readonly TestStorage Storage = new();

    private static readonly Lazy<HeadlessUnitTestSession> Session = new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));

    #endregion

    #region Public Methods

    /// <summary>Found by its name.</summary>
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<RechargedApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont()
            .AfterPlatformServicesSetup(_ => AvaloniaLocator.CurrentMutable
                .Bind<IPlatformSettings>().ToConstant(new TestPlatformSettings())
                .Bind<IStorageProviderFactory>().ToConstant(Storage));
    }

    #endregion

    #region Internal Methods

    /// <param name="test">The test, which can use the user interface.</param>
    /// <param name="isMotionReduced">True to run it as if animations were switched off in the system.</param>
    internal static Task RunAsync(Func<Task> test, bool isMotionReduced = false)
    {
        return Session.Value.Dispatch(
            async () =>
            {
                SystemMotion.TestValue = isMotionReduced;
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
