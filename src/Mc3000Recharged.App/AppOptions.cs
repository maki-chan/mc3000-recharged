using System.Globalization;
using Mc3000Recharged.App.Connection;

namespace Mc3000Recharged.App;

/// <summary>What the app was started with. Unknown arguments are ignored, because there is no console to report them on.</summary>
internal sealed record AppOptions(bool Simulate, double Speed)
{
    #region Constants

    private const string SimulateOption = "--simulate";
    private const string SpeedOption = "--speed";
    private const double MaximumSpeed = 100_000;

    #endregion

    #region Internal Methods

    internal static AppOptions Parse(IReadOnlyList<string> arguments)
    {
        return new AppOptions(arguments.Contains(SimulateOption), ParseSpeed(arguments.SkipWhile(x => x != SpeedOption).Skip(1).FirstOrDefault()));
    }

    /// <summary>Returns null without the simulator, because the app cannot connect by USB yet.</summary>
    internal IChargerConnector? CreateConnector() => Simulate ? new SimulatedChargerConnector(Speed) : null;

    #endregion

    #region Private Methods

    private static double ParseSpeed(string? text)
    {
        var isNumber = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var speed);

        return isNumber && speed is > 0 and <= MaximumSpeed ? speed : 1;
    }

    #endregion
}
