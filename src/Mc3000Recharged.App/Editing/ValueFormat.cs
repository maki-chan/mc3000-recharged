using System.Globalization;

namespace Mc3000Recharged.App.Editing;

/// <summary>How the numbers of a setting are shown and entered.</summary>
/// <param name="Unit">The unit that is shown. Empty for a plain number.</param>
/// <param name="IsMilli">True if the library uses a thousandth of this unit, for example mV instead of V.</param>
internal sealed record ValueFormat(string Unit, bool IsMilli = false)
{
    #region Constants

    private const decimal MilliPerUnit = 1000;

    /// <summary>Always two decimal places, and a third one only if it is needed, so that no digit is hidden.</summary>
    private const string MilliFormat = "0.00#";

    #endregion

    #region Internal Methods

    /// <summary>The number as it is entered, without separators for thousands.</summary>
    internal string Format(int value, CultureInfo culture)
    {
        return IsMilli ? (value / MilliPerUnit).ToString(MilliFormat, culture) : value.ToString(culture);
    }

    /// <summary>The number as it is read in a text, with separators for thousands.</summary>
    internal string FormatForReading(int value, CultureInfo culture) => IsMilli ? Format(value, culture) : value.ToString("N0", culture);

    /// <summary>
    /// Understands a comma and a point as the decimal separator in every language. Separators for thousands are refused,
    /// because 1.500 could then mean two very different values.
    /// </summary>
    internal bool TryParse(string? text, out int value)
    {
        value = 0;
        var normalized = text?.Trim().Replace(',', '.');
        var styles = IsMilli ? NumberStyles.AllowDecimalPoint : NumberStyles.None;

        if (!decimal.TryParse(normalized, styles, CultureInfo.InvariantCulture, out var number) || number > int.MaxValue / MilliPerUnit)
        {
            return false;
        }

        var scaled = IsMilli ? number * MilliPerUnit : number;
        value = (int)scaled;

        return value == scaled;
    }

    #endregion
}
