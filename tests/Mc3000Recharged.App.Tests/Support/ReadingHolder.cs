using Avalonia.Threading;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>
/// Holds back a reading after the charger has answered and before the app gets it, as if the system was busy at this moment. This
/// works because the client asks for the time in between.
/// </summary>
internal sealed class ReadingHolder : TimeProvider
{
    #region Fields

    private readonly ManualResetEventSlim _release = new(initialState: true);
    private volatile bool _isHolding;

    #endregion

    #region Properties

    /// <summary>True as soon as there is a reading that the app does not have yet.</summary>
    internal bool IsHolding => _isHolding;

    #endregion

    #region Public Methods

    public override DateTimeOffset GetUtcNow()
    {
        // The user interface must not be blocked, because the test runs there. Then, the next reading is held back.
        if (!_release.IsSet && !Dispatcher.UIThread.CheckAccess())
        {
            _isHolding = true;
            _release.Wait(TestApp.Timeout);
            _isHolding = false;
        }

        return base.GetUtcNow();
    }

    #endregion

    #region Internal Methods

    internal Task HoldNextAsync()
    {
        _release.Reset();

        return TestApp.WaitUntilAsync(() => IsHolding);
    }

    internal void Release() => _release.Set();

    #endregion
}
