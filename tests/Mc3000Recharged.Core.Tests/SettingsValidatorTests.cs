using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

public sealed class SettingsValidatorTests
{
    #region Properties

    public static TheoryData<BatteryType> WritableTypes { get; } =
        [BatteryType.LiIon, BatteryType.LiFe, BatteryType.LiHv, BatteryType.NiMh, BatteryType.NiCd, BatteryType.Eneloop, BatteryType.Lto];

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(BatteryType.LiIon, 4000, 4250, 2500, 3650, 3980, 4180)]
    [InlineData(BatteryType.LiFe, 3400, 3650, 2000, 3150, 3380, 3580)]
    [InlineData(BatteryType.LiHv, 4100, 4400, 2650, 3750, 4080, 4330)]
    [InlineData(BatteryType.NiMh, 1470, 1800, 100, 1100, 1300, 1450)]
    [InlineData(BatteryType.NiCd, 1470, 1800, 100, 1100, 1300, 1450)]
    [InlineData(BatteryType.Eneloop, 1480, 1800, 500, 1000, 1300, 1450)]
    [InlineData(BatteryType.Lto, 2600, 2900, 1500, 2250, 2580, 2830)]
    public void Validate_VoltageAtLimit_IsAccepted(
        BatteryType type, int chargeMin, int chargeMax, int dischargeMin, int dischargeMax, int restartMin, int restartMax)
    {
        var settings = SimulatedCharger.CreateSettings(type);

        AssertRange(chargeMin, chargeMax, value => settings with { ChargeCutoffMv = value });
        AssertRange(dischargeMin, dischargeMax, value => settings with { DischargeCutoffMv = value });
        AssertRange(restartMin, restartMax, value => settings with { RestartVoltageMv = value });
    }

    [Theory]
    [MemberData(nameof(WritableTypes))]
    public void Validate_RestartVoltage_MustBeOffOrInsideLimits(BatteryType type)
    {
        var settings = SimulatedCharger.CreateSettings(type);

        var problemsIfOff = SettingsValidator.Validate(settings with { RestartVoltageMv = 0 });
        var problemsBelowLimit = new[] { -1, 1, 100, BatteryLimits.For(type).Restart.Minimum - 1 }
            .Select(value => SettingsValidator.Validate(settings with { RestartVoltageMv = value }));

        problemsIfOff.Should().BeEmpty();
        problemsBelowLimit.Should().AllSatisfy(problems => problems.Should().ContainSingle());
    }

    [Theory]
    [InlineData(BatteryType.LiIon, 3650, 4000)]
    [InlineData(BatteryType.LiFe, 3150, 3400)]
    [InlineData(BatteryType.LiHv, 3750, 4100)]
    [InlineData(BatteryType.Lto, 2250, 2600)]
    public void Validate_StorageMode_UsesStorageRange(BatteryType type, int minimum, int maximum)
    {
        var settings = SimulatedCharger.CreateSettings(type) with { Mode = ChargeMode.StorageOrBreakIn };

        AssertRange(minimum, maximum, value => settings with { ChargeCutoffMv = value });
    }

    [Fact]
    public void Validate_BreakInMode_UsesChargeRange()
    {
        var settings = SimulatedCharger.CreateSettings(BatteryType.NiMh) with { Mode = ChargeMode.StorageOrBreakIn };

        AssertRange(1470, 1800, value => settings with { ChargeCutoffMv = value });
    }

    [Theory]
    [MemberData(nameof(WritableTypes))]
    public void Validate_CommonValueAtLimit_IsAccepted(BatteryType type)
    {
        var settings = SimulatedCharger.CreateSettings(type);

        AssertRange(0, 10000, value => settings with { CapacityMah = value });
        AssertRange(50, type.IsLithium ? 3000 : 2000, value => settings with { ChargeCurrentMa = value, ChargeEndCurrentMa = 0 });
        AssertRange(50, 1000, value => settings with { DischargeCurrentMa = value, DischargeEndCurrentMa = 0 });
        AssertRange(0, 1000, value => settings with { ChargeEndCurrentMa = value });
        AssertRange(0, 500, value => settings with { DischargeEndCurrentMa = value });
        AssertRange(1, 99, value => settings with { Cycles = value });
        AssertRange(0, 240, value => settings with { ChargeRestMinutes = value });
        AssertRange(0, 240, value => settings with { DischargeRestMinutes = value });
        AssertRange(3, 20, value => settings with { DeltaPeakMv = value });
        AssertRange(0, 300, value => settings with { TrickleCurrentMa = value }, step: 10);
        AssertRange(20, 70, value => settings with { CutTemperature = value });
        AssertRange(68, 158, value => settings with { CutTemperature = value, TemperatureUnit = TemperatureUnit.Fahrenheit });
        AssertRange(0, 1440, value => settings with { CutTimeMinutes = value });
    }

    [Theory]
    [InlineData(BatteryType.NiZn)]
    [InlineData(BatteryType.Ram)]
    [InlineData((BatteryType)9)]
    public void Validate_UnsupportedBatteryType_ReportsError(BatteryType type)
    {
        var problems = SettingsValidator.Validate(TestData.VectorSettings with { BatteryType = type });

        problems.Should().NotBeEmpty();
    }

    [Fact]
    public void Validate_UnknownModeOrUnitOrUnevenTrickleCurrent_ReportsError()
    {
        var unknownMode = SettingsValidator.Validate(TestData.VectorSettings with { Mode = (ChargeMode)5 });
        var unknownCycleMode = SettingsValidator.Validate(TestData.VectorSettings with { CycleMode = (CycleMode)4 });
        var unevenTrickleCurrent = SettingsValidator.Validate(TestData.VectorSettings with { TrickleCurrentMa = 55 });

        var unknownUnit = SettingsValidator.Validate(TestData.VectorSettings with { TemperatureUnit = (TemperatureUnit)2 });

        unknownMode.Should().ContainSingle();
        unknownCycleMode.Should().ContainSingle();
        unevenTrickleCurrent.Should().ContainSingle();
        unknownUnit.Should().Equal("Temperature unit 2 is unknown.");
    }

    [Fact]
    public void EnsureValid_SeveralProblems_ReportsAllOfThem()
    {
        var settings = TestData.VectorSettings with { Cycles = 0, CutTemperature = 90 };

        var act = () => SettingsValidator.EnsureValid(settings);

        act.Should().ThrowExactly<SettingsRejectedException>()
            .Which.Reasons.Should().Equal("Cycles 0 is outside 1-99.", "Cut temperature 90 °C is outside 20-70 °C.");
    }

    #endregion

    #region Private Methods

    private static void AssertRange(int minimum, int maximum, Func<int, SlotSettings> create, int step = 1)
    {
        var atMinimum = SettingsValidator.Validate(create(minimum));
        var atMaximum = SettingsValidator.Validate(create(maximum));
        var belowMinimum = SettingsValidator.Validate(create(minimum - step));
        var aboveMaximum = SettingsValidator.Validate(create(maximum + step));

        atMinimum.Should().BeEmpty();
        atMaximum.Should().BeEmpty();
        belowMinimum.Should().ContainSingle();
        aboveMaximum.Should().NotBeEmpty();
    }

    #endregion
}
