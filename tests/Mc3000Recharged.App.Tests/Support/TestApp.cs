using Avalonia;
using Avalonia.Controls.Platform;
using Avalonia.Headless;
using Avalonia.Platform;
using Avalonia.Threading;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.Core.Enums;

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
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false,

                // Skia draws in this format. With the default one, it would have to convert every pixel of every frame.
                FrameBufferFormat = PixelFormat.Bgra8888,
            })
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

    /// <summary>
    /// Waits until all slots show values. Reads them with the highest rate until then, because a round through all slots takes a second
    /// with the usual one, and more than a hundred tests begin this way. After that, the rate is the same as before.
    /// </summary>
    internal static async Task WaitForValuesAsync(AppSession session)
    {
        var rate = session.Monitor.PollingRate;
        session.Monitor.PollingRate = PollingRate.HighestResolution;
        await WaitUntilAsync(() => session.MainViewModel.Monitor.Slots.All(slot => slot.HasResistance));
        session.Monitor.PollingRate = rate;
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
