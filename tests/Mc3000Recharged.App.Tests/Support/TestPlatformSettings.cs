using Avalonia.Input;
using Avalonia.Platform;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>
/// Makes two clicks at the same position a double-click, no matter how slow the computer is. Avalonia measures the real time between
/// them, even without real windows.
/// </summary>
internal sealed class TestPlatformSettings : DefaultPlatformSettings
{
    #region Public Methods

    public override TimeSpan GetDoubleTapTime(PointerType type) => TimeSpan.FromHours(1);

    #endregion
}
