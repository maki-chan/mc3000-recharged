using System.Globalization;

namespace Mc3000Recharged.Cli.Commands;

/// <summary>Reads numbers from the command line, always with a decimal point and independent of the system language.</summary>
internal static class PositiveNumber
{
    #region Constants

    internal const double Maximum = 100_000;

    #endregion

    #region Internal Methods

    /// <summary>Returns null unless the text is a number that is greater than 0 and not above the maximum.</summary>
    internal static double? Parse(string? text)
    {
        var isNumber = double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value);

        return isNumber && value is > 0 and <= Maximum ? value : null;
    }

    #endregion
}
