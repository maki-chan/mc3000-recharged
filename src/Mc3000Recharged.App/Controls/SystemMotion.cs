using System.Runtime.InteropServices;

namespace Mc3000Recharged.App.Controls;

/// <summary>Tells whether the user has switched off animations in the system. Avalonia does not offer this.</summary>
internal static class SystemMotion
{
    #region Constants

    private const uint GetClientAreaAnimation = 0x1042;

    #endregion

    #region Properties

    /// <summary>Only known on Windows, where it is the setting "Animation effects". Always false on other systems.</summary>
    internal static bool IsReduced
    {
        get
        {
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
