using System.Globalization;
using Mc3000Recharged.App.Connection;

namespace Mc3000Recharged.App;

/// <summary>What the app was started with. Unknown arguments are ignored, because there is no console to report them on.</summary>
/// <param name="Simulate">Uses the simulated charger instead of a real one.</param>
/// <param name="Speed">How fast the simulated charger runs.</param>
/// <param name="AllowsWriting">Test mode: a real charger can be written to, started and stopped. It has no effect on the simulated one.</param>
internal sealed record AppOptions(bool Simulate, double Speed, bool AllowsWriting)
{
    #region Constants

    private const string SimulateOption = "--simulate";
    private const string SpeedOption = "--speed";
    private const string AllowWritingOption = "--allow-writing";
    private const double MaximumSpeed = 100_000;

    #endregion

    #region Internal Methods

    internal static AppOptions Parse(IReadOnlyList<string> arguments)
    {
        return new AppOptions(
            arguments.Contains(SimulateOption),
            ParseSpeed(arguments.SkipWhile(x => x != SpeedOption).Skip(1).FirstOrDefault()),
            arguments.Contains(AllowWritingOption));
    }

    internal IChargerConnector CreateConnector()
    {
        return Simulate ? new SimulatedChargerConnector(Speed) : new UsbChargerConnector(AllowsWriting);
    }

    #endregion

    #region Private Methods

    private static double ParseSpeed(string? text)
    {
        var isNumber = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var speed);

        return isNumber && speed is > 0 and <= MaximumSpeed ? speed : 1;
    }

    #endregion
}
