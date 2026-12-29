using Mc3000Recharged.Core.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.Enums;

/// <summary>What the large chart can show, also in combination. The names are stored in the settings.</summary>
[Flags]
internal enum Quantity
{
    None = 0,
    Voltage = 1,
    Current = 2,
    Capacity = 4,
    Temperature = 8,
    All = Voltage | Current | Capacity | Temperature,
}

/// <summary>Name, unit and look of the single quantities.</summary>
internal static class QuantityExtensions
{
    #region Constants

    private const double FineResolution = 0.001;
    private const double CoarseResolution = 0.1;
    private const double FahrenheitAtZeroCelsius = 32;
    private const double FahrenheitPerCelsius = 1.8;

    #endregion

    #region Fields

    /// <summary>The single quantities, in the order in which they are shown.</summary>
    internal static readonly IReadOnlyList<Quantity> Each =
        [Quantity.Voltage, Quantity.Current, Quantity.Capacity, Quantity.Temperature];

    // Different lines, so that the curves can also be told apart without their colors.
    private static readonly float[] CurrentDashes = [8, 4];
    private static readonly float[] CapacityDashes = [2, 3];
    private static readonly float[] TemperatureDashes = [9, 3, 2, 3];

    #endregion

    extension(Quantity quantity)
    {
        #region Properties

        internal TextKey Text => quantity switch
        {
            Quantity.Voltage => TextKey.Voltage,
            Quantity.Current => TextKey.Current,
            Quantity.Capacity => TextKey.Capacity,
            Quantity.Temperature => TextKey.Temperature,
            _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a single quantity."),
        };

        /// <summary>The smallest possible difference between two values of the charger. For temperatures in °C.</summary>
        internal double Resolution => quantity is Quantity.Voltage or Quantity.Current ? FineResolution : CoarseResolution;

        /// <summary>How the value is written next to its unit, with the same precision everywhere.</summary>
        internal string NumberFormat => quantity switch
        {
            Quantity.Capacity => "N0",
            Quantity.Temperature => "F1",
            _ => "F2",
        };

        /// <summary>The name of the color in Styles/Colors.axaml.</summary>
        internal string BrushKey => $"{quantity}Brush";

        /// <summary>The lengths of the dashes and the gaps between them in pixels. Empty for a solid line.</summary>
        internal IReadOnlyList<float> Dashes => quantity switch
        {
            Quantity.Current => CurrentDashes,
            Quantity.Capacity => CapacityDashes,
            Quantity.Temperature => TemperatureDashes,
            _ => [],
        };

        #endregion

        #region Internal Methods

        /// <param name="temperatureUnit">The unit that the charger is set to.</param>
        internal string GetUnit(TemperatureUnit temperatureUnit) => quantity switch
        {
            Quantity.Voltage => "V",
            Quantity.Current => "A",
            Quantity.Capacity => "mAh",
            Quantity.Temperature => temperatureUnit.Symbol,
            _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a single quantity."),
        };

        /// <summary>Converts a value of the history to the unit of its axis. All temperatures in the history are in °C.</summary>
        internal double ToAxis(double value, TemperatureUnit temperatureUnit)
        {
            return quantity == Quantity.Temperature && temperatureUnit == TemperatureUnit.Fahrenheit
                ? (value * FahrenheitPerCelsius) + FahrenheitAtZeroCelsius
                : value;
        }

        /// <summary>The opposite of <see cref="ToAxis"/>.</summary>
        internal double FromAxis(double value, TemperatureUnit temperatureUnit)
        {
            return quantity == Quantity.Temperature && temperatureUnit == TemperatureUnit.Fahrenheit
                ? (value - FahrenheitAtZeroCelsius) / FahrenheitPerCelsius
                : value;
        }

        /// <summary>Returns a value of the history together with its unit, in the same way as the charger shows it.</summary>
        internal string FormatValue(float? value, IFormatProvider culture, TemperatureUnit temperatureUnit)
        {
            // A float is not exactly the value of the charger, which only has one decimal.
            var number = quantity == Quantity.Temperature && value is { } celsius
                ? temperatureUnit.FromCelsius(Math.Round((decimal)celsius, 1)).ToString(quantity.NumberFormat, culture)
                : value?.ToString(quantity.NumberFormat, culture);

            return $"{number ?? "–"} {quantity.GetUnit(temperatureUnit)}";
        }

        /// <summary>Returns null for a solid line. The caller has to dispose the effect.</summary>
        /// <param name="offset">How much of the pattern has already passed at the beginning of the line, in pixels.</param>
        internal SKPathEffect? CreateDashEffect(float offset = 0)
        {
            return quantity.Dashes is { Count: > 0 } dashes ? SKPathEffect.CreateDash([.. dashes], offset % dashes.Sum()) : null;
        }

        #endregion
    }
}
