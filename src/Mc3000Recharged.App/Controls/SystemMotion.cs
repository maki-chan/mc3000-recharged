using System.Runtime.InteropServices;

namespace Mc3000Recharged.App.Controls;

/// <summary>Tells whether the user has switched off animations in the system. Avalonia does not offer this.</summary>
internal static class SystemMotion
{
    #region Constants

    private const uint GetClientAreaAnimation = 0x1042;

    #endregion

    #region Properties

    /// <summary>Replaces the setting of the system in tests, so that they do not depend on the computer. Null in the app.</summary>
    internal static bool? TestValue { get; set; }

    /// <summary>Only known on Windows, where it is the setting "Animation effects". Always false on other systems.</summary>
    internal static bool IsReduced
    {
        get
        {
            if (TestValue is { } testValue)
            {
                return testValue;
            }

            var isEnabled = 1;

            return OperatingSystem.IsWindows() && SystemParametersInfo(GetClientAreaAnimation, 0, ref isEnabled, 0) && isEnabled == 0;
        }
    }

    #endregion

    #region Private Methods

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, ref int value, uint update);

    #endregion
}
