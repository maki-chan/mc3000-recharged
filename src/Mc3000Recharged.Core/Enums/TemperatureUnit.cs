namespace Mc3000Recharged.Core.Enums;

/// <summary>
/// The unit that the charger is set to in its menu. It applies to its display, to all temperatures that it sends, and to the cut
/// temperature that it stores.
/// </summary>
public enum TemperatureUnit : byte
{
    Celsius = 0,
    Fahrenheit = 1,
}

/// <summary>Converts temperatures between °C and the unit of the charger.</summary>
public static class TemperatureUnitExtensions
{
    #region Constants

    private const decimal FahrenheitAtZeroCelsius = 32;
    private const decimal FahrenheitPerCelsius = 1.8m;
    private const int Decimals = 1;

    /// <summary>The charger calculates with tenths of a degree.</summary>
    private const decimal TenthsPerDegree = 10;

    #endregion

    extension(TemperatureUnit unit)
    {
        #region Properties

        /// <summary>The sign that is shown after a temperature.</summary>
        public string Symbol => unit switch
        {
            TemperatureUnit.Celsius => "°C",
            TemperatureUnit.Fahrenheit => "°F",
            _ => "°",
        };

        #endregion

        #region Public Methods

        /// <summary>
        /// Converts a temperature in °C in the same way as the charger, which drops everything after the first decimal. It
        /// therefore looks the same as on its display.
        /// </summary>
        public decimal FromCelsius(decimal temperature)
        {
            return unit == TemperatureUnit.Fahrenheit
                ? (Math.Truncate(temperature * FahrenheitPerCelsius * TenthsPerDegree) / TenthsPerDegree) + FahrenheitAtZeroCelsius
                : temperature;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Converts a temperature that the charger has sent to °C. The charger measures in tenths of a °C, so rounding restores the
        /// original value.
        /// </summary>
        internal decimal ToCelsius(decimal temperature)
        {
            return unit == TemperatureUnit.Fahrenheit
                ? Math.Round((temperature - FahrenheitAtZeroCelsius) / FahrenheitPerCelsius, Decimals, MidpointRounding.AwayFromZero)
                : temperature;
        }

        #endregion
    }
}
