using System.Globalization;
using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests how changes are applied to the settings of several slots, and which values can be entered.</summary>
public sealed class SettingsDraftTests
{
    #region Fields

    private static readonly SlotSettings LiIon = SimulatedCharger.CreateSettings(BatteryType.LiIon);
    private static readonly SlotSettings Eneloop = SimulatedCharger.CreateSettings(BatteryType.Eneloop);

    #endregion

    #region Public Methods

    public static TheoryData<BatteryType> WritableTypes() => [.. Enum.GetValues<BatteryType>().Where(SettingsValidator.IsWritable)];

    [Fact]
    public void Change_DifferentSlots_KeepsMixedValues()
    {
        var draft = Create(LiIon with { CapacityMah = 2300 }, Eneloop with { CapacityMah = 0 });

        draft.Change(SlotSetting.ChargeCurrent, 800);

        draft.ChangeCount.Should().Be(1);
        draft.GetCommonValue(SlotSetting.CapacityLimit).Should().BeNull();
        draft.Wanted.Select(slot => slot.Settings).Should().Equal(
            LiIon with { CapacityMah = 2300, ChargeCurrentMa = 800 },
            Eneloop with { CapacityMah = 0, ChargeCurrentMa = 800 });
    }

    [Fact]
    public void Change_BackToOriginalValue_IsNoChange()
    {
        var draft = Create(LiIon);

        draft.Change(SlotSetting.ChargeCurrent, 800);
        draft.Change(SlotSetting.ChargeCurrent, LiIon.ChargeCurrentMa);

        draft.ChangeCount.Should().Be(0);
    }

    /// <summary>The battery type and the mode replace voltages, so no combination may leave one of them behind.</summary>
    [Fact]
    public void ChangeAll_EveryBatteryTypeAndMode_ReplacesAllValuesInAllSlots()
    {
        var types = Enum.GetValues<BatteryType>().Where(SettingsValidator.IsWritable).ToArray();
        var wrong = new List<string>();

        foreach (var (old, type, mode) in types.SelectMany(old => types.SelectMany(type => Enum.GetValues<ChargeMode>().Select(mode => (old, type, mode)))))
        {
            var limits = BatteryLimits.For(type);
            var wanted = SimulatedCharger.CreateSettings(type) with
            {
                Mode = mode,
                ChargeCurrentMa = 650,
                ChargeCutoffMv = limits.ChargeCutoffFor(mode).Minimum,
                DischargeCutoffMv = limits.DischargeCutoff.Maximum,
                RestartVoltageMv = limits.Restart.Minimum,
                CutTimeMinutes = 77,
            };
            var draft = Create(SimulatedCharger.CreateSettings(old), SimulatedCharger.CreateSettings(old) with { Mode = ChargeMode.StorageOrBreakIn });
            draft.Change(SlotSetting.Cycles, 9);

            draft.ChangeAll(wanted);

            wrong.AddRange(draft.Wanted.Where(slot => slot.Settings != wanted).Select(slot => $"{old} to {type}, {mode}, slot {slot.Slot}"));
        }

        wrong.Should().BeEmpty();
    }

    [Fact]
    public void ChangeAll_OtherUnit_ConvertsTheTemperature()
    {
        var draft = Create(LiIon with { CutTemperature = 140, TemperatureUnit = TemperatureUnit.Fahrenheit });

        draft.ChangeAll(Eneloop with { CutTemperature = 45, TemperatureUnit = TemperatureUnit.Celsius });

        draft.Wanted.Single().Settings.Should().Be(Eneloop with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit });
    }

    [Fact]
    public void Load_OtherTemperatureUnit_DropsAllChanges()
    {
        var draft = Create(LiIon);
        draft.Change(SlotSetting.CutOffTemperature, 65);
        draft.Change(SlotSetting.ChargeCurrent, 800);
        var fahrenheit = LiIon with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit };

        draft.Load(new Dictionary<int, SlotSettings> { [0] = fahrenheit });

        draft.TemperatureUnit.Should().Be(TemperatureUnit.Fahrenheit);
        draft.Wanted.Single().Settings.Should().Be(fahrenheit);
    }

    [Fact]
    public void Change_SlotsReadInDifferentUnits_AppliesTemperatureOnlyInItsUnit()
    {
        var draft = Create(LiIon with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit }, LiIon);

        draft.Change(SlotSetting.CutOffTemperature, 75);

        draft.Wanted.Select(slot => (slot.Settings.CutTemperature, slot.Settings.TemperatureUnit))
            .Should().Equal((75, TemperatureUnit.Fahrenheit), (45, TemperatureUnit.Celsius));
    }

    [Fact]
    public void DescribeDeviation_SameNumberInOtherUnit_NamesBothUnits()
    {
        var localizer = new Localizer(AppLanguage.English);
        var field = new NumberField(SlotSetting.CutOffTemperature, Create(LiIon), localizer, canEdit: true, changed: () => { });

        var deviation = field.DescribeDeviation(0, LiIon, LiIon with { TemperatureUnit = TemperatureUnit.Fahrenheit });
        var none = field.DescribeDeviation(0, LiIon, LiIon);

        deviation.Should().Be("Slot 1, Cut-off temperature: 45 °F instead of 45 °C");
        none.Should().BeNull();
    }

    [Fact]
    public void Change_BatteryType_ReplacesAllVoltages()
    {
        var draft = Create(LiIon with { ChargeCurrentMa = 3000 });
        draft.Change(SlotSetting.ChargeEndVoltage, 4100);

        draft.Change(SlotSetting.BatteryType, (int)BatteryType.NiMh);

        var limits = BatteryLimits.For(BatteryType.NiMh);
        draft.Wanted.Single().Settings.Should().Be(LiIon with
        {
            BatteryType = BatteryType.NiMh,
            ChargeCurrentMa = 3000,
            ChargeCutoffMv = limits.ChargeCutoff.Default,
            DischargeCutoffMv = limits.DischargeCutoff.Default,
            RestartVoltageMv = limits.Restart.Default,
        });
    }

    [Fact]
    public void Change_BatteryTypeWithoutRestart_KeepsRestartOff()
    {
        var draft = Create(LiIon with { RestartVoltageMv = SlotSettings.RestartOff });

        draft.Change(SlotSetting.BatteryType, (int)BatteryType.NiMh);

        draft.GetCommonValue(SlotSetting.RestartVoltage).Should().Be(SlotSettings.RestartOff);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Change_BatteryTypeWhileStoring_DoesNotBecomeBreakIn(bool isStorageChosenHere)
    {
        var draft = Create(isStorageChosenHere ? LiIon : LiIon with { Mode = ChargeMode.StorageOrBreakIn, ChargeCutoffMv = 3800 });
        draft.Change(SlotSetting.Mode, (int)ChargeMode.StorageOrBreakIn);

        draft.Change(SlotSetting.BatteryType, (int)BatteryType.NiMh);

        var settings = draft.Wanted.Single().Settings;
        settings.Program.Should().Be(SlotProgram.Charge);
        SettingsValidator.Validate(settings).Should().BeEmpty();
    }

    [Fact]
    public void Change_ModeToStorageAndBack_UsesMatchingVoltage()
    {
        var draft = Create(LiIon);

        draft.Change(SlotSetting.Mode, (int)ChargeMode.StorageOrBreakIn);
        var storage = draft.GetCommonValue(SlotSetting.ChargeEndVoltage);
        draft.Change(SlotSetting.ChargeEndVoltage, 3700);
        draft.Change(SlotSetting.Mode, (int)ChargeMode.Charge);

        storage.Should().Be(3800);
        draft.ChangeCount.Should().Be(0);
    }

    [Fact]
    public void Change_ModeWithSameLimits_KeepsEnteredVoltage()
    {
        var draft = Create(LiIon);
        draft.Change(SlotSetting.ChargeEndVoltage, 4100);

        draft.Change(SlotSetting.Mode, (int)ChargeMode.Refresh);

        draft.GetCommonValue(SlotSetting.ChargeEndVoltage).Should().Be(4100);
    }

    [Theory]
    [MemberData(nameof(WritableTypes))]
    public void Change_EveryBatteryTypeAndMode_ResultsInAllowedVoltages(BatteryType type)
    {
        foreach (var original in new[] { LiIon, Eneloop })
        {
            foreach (var mode in Enum.GetValues<ChargeMode>())
            {
                var draft = Create(original);

                draft.Change(SlotSetting.BatteryType, (int)type);
                draft.Change(SlotSetting.Mode, (int)mode);

                SettingsValidator.Validate(draft.Wanted.Single().Settings).Should().BeEmpty();
            }
        }
    }

    [Theory]
    [MemberData(nameof(WritableTypes))]
    public void GetRange_EverySetting_AgreesWithValidator(BatteryType type)
    {
        foreach (var mode in Enum.GetValues<ChargeMode>())
        {
            var valid = SimulatedCharger.CreateSettings(type).With(SlotSetting.Mode, (int)mode);

            foreach (var setting in Enum.GetValues<SlotSetting>())
            {
                if (valid.GetRange(setting) is not { } range)
                {
                    continue;
                }

                // The end currents are limited by the currents, so these must not fall below them here.
                var settings = valid with { ChargeEndCurrentMa = 0, DischargeEndCurrentMa = 0 };
                int[] values = [range.Minimum - range.Step, range.Minimum, range.Maximum, range.Maximum + range.Step, 0];

                foreach (var value in values)
                {
                    var isAllowed = SettingsValidator.Validate(settings.With(setting, value)).Count == 0;

                    range.Includes(value).Should().Be(isAllowed, $"{setting} = {value} for {type} in mode {mode}");
                }
            }
        }
    }

    [Theory]
    [InlineData("0.8", 800)]
    [InlineData("0,80", 800)]
    [InlineData(" 1 ", 1000)]
    [InlineData("4.205", 4205)]
    [InlineData("1.0005", null)]
    [InlineData("1.000,5", null)]
    [InlineData("-1", null)]
    [InlineData("", null)]
    [InlineData("1e3", null)]
    [InlineData("99999999999", null)]
    public void TryParse_Volts_UnderstandsBothSeparators(string text, int? expected)
    {
        var isNumber = SlotSetting.ChargeEndVoltage.GetFormat(TemperatureUnit.Celsius).TryParse(text, out var value);

        isNumber.Should().Be(expected is not null);
        (isNumber ? value : (int?)null).Should().Be(expected);
    }

    [Theory]
    [InlineData("2300", 2300)]
    [InlineData("2.300", null)]
    [InlineData("2,300", null)]
    public void TryParse_Capacity_RefusesSeparators(string text, int? expected)
    {
        var isNumber = SlotSetting.CapacityLimit.GetFormat(TemperatureUnit.Celsius).TryParse(text, out var value);

        (isNumber ? value : (int?)null).Should().Be(expected);
    }

    [Fact]
    public void Format_Volts_HidesNoDigit()
    {
        var format = SlotSetting.ChargeEndVoltage.GetFormat(TemperatureUnit.Celsius);

        var texts = new[] { 4200, 4205 }.Select(value => format.Format(value, CultureInfo.GetCultureInfo("de-DE")));

        texts.Should().Equal("4,20", "4,205");
    }

    [Theory]
    [InlineData(BatteryType.Ram, 2, "Discharge")]
    [InlineData(BatteryType.NiZn, 3, "Cycle")]
    [InlineData(BatteryType.NiZn, 4, "Unknown")]
    [InlineData(BatteryType.Lto, 2, "Storage")]
    [InlineData(BatteryType.NiCd, 2, "BreakIn")]
    [InlineData(BatteryType.LiIon, 9, "Unknown")]
    public void GetProgram_SpecialCodes_DependOnBatteryType(BatteryType type, byte mode, string expected)
    {
        var program = type.GetProgram((ChargeMode)mode);

        program.ToString().Should().Be(expected);
    }

    #endregion

    #region Private Methods

    private static SettingsDraft Create(params SlotSettings[] settings)
    {
        var draft = new SettingsDraft();
        draft.Load(settings.Index().ToDictionary(slot => slot.Index, slot => slot.Item));

        return draft;
    }

    #endregion
}
