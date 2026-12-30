using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

public sealed class SlotSettingsTests
{
    #region Public Methods

    /// <summary>The number must never stay the same, because the charger does not stop at 45 °F.</summary>
    [Theory]
    [InlineData(20, 68)]
    [InlineData(45, 113)]
    [InlineData(46, 114)]
    [InlineData(70, 158)]
    public void ConvertTo_Fahrenheit_ConvertsOnlyTheTemperatureAndRoundsDown(int celsius, int expected)
    {
        var settings = TestData.VectorSettings with { CutTemperature = celsius, TemperatureUnit = TemperatureUnit.Celsius };

        var converted = settings.ConvertTo(TemperatureUnit.Fahrenheit);

        converted.Should().Be(settings with { CutTemperature = expected, TemperatureUnit = TemperatureUnit.Fahrenheit });
    }

    [Fact]
    public void ConvertTo_EveryAllowedFahrenheit_IsNeverHigherAndStaysAllowed()
    {
        var fahrenheit = Enumerable.Range(68, 158 - 68 + 1).ToArray();

        var celsius = fahrenheit
            .Select(temperature => TestData.VectorSettings with { CutTemperature = temperature, TemperatureUnit = TemperatureUnit.Fahrenheit })
            .Select(settings => settings.ConvertTo(TemperatureUnit.Celsius))
            .ToArray();

        // Whole numbers, which C# rounds down here.
        celsius.Select(settings => settings.CutTemperature).Should().Equal(fahrenheit.Select(temperature => (temperature - 32) * 5 / 9));
        celsius.Should().OnlyContain(settings => SettingsValidator.Validate(settings).Count == 0);
    }

    [Fact]
    public void ConvertTo_SameUnit_ChangesNothing()
    {
        var settings = TestData.VectorSettings with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit };

        var converted = settings.ConvertTo(TemperatureUnit.Fahrenheit);

        converted.Should().Be(settings);
    }

    [Theory]
    [InlineData((TemperatureUnit)2, TemperatureUnit.Celsius)]
    [InlineData(TemperatureUnit.Celsius, (TemperatureUnit)2)]
    [InlineData((TemperatureUnit)2, (TemperatureUnit)2)]
    public void ConvertTo_UnknownUnit_Throws(TemperatureUnit old, TemperatureUnit unit)
    {
        var settings = TestData.VectorSettings with { TemperatureUnit = old };

        var act = () => settings.ConvertTo(unit);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    #endregion
}
