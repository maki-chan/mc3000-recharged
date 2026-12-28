using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Tests;

public sealed class TemperatureUnitTests
{
    #region Public Methods

    [Fact]
    public void Convert_EveryTemperatureOfFirmware_LosesNothing()
    {
        // From -10.0 to 110.0 °C, in tenths. Firmware 1.27 converts with integers, so it drops the rest.
        var measured = Enumerable.Range(-100, 1201).Select(tenths => tenths / 10m).ToArray();
        var sent = Enumerable.Range(-100, 1201).Select(tenths => (tenths * 9 / 5) + 320).Select(tenths => tenths / 10m).ToArray();

        var shown = measured.Select(temperature => TemperatureUnit.Fahrenheit.FromCelsius(temperature));
        var restored = sent.Select(temperature => TemperatureUnit.Fahrenheit.ToCelsius(temperature));

        shown.Should().Equal(sent);
        restored.Should().Equal(measured);
    }

    [Theory]
    [InlineData(TemperatureUnit.Celsius, 45, "°C")]
    [InlineData(TemperatureUnit.Fahrenheit, 113, "°F")]
    [InlineData((TemperatureUnit)2, 45, "°")]
    public void FromCelsius_EachUnit_HasNumberAndSymbol(TemperatureUnit unit, int expected, string symbol)
    {
        var temperature = unit.FromCelsius(45);
        var celsius = unit.ToCelsius(temperature);

        temperature.Should().Be(expected);
        celsius.Should().Be(45);
        unit.Symbol.Should().Be(symbol);
    }

    #endregion
}
