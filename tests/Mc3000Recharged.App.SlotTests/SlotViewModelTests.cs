using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.SlotTests;

public sealed class SlotViewModelTests
{
    #region Fields

    private static readonly LiveData Data = new()
    {
        BatteryType = BatteryType.LiIon,
        Status = SlotStatus.Charge,
        Elapsed = new TimeSpan(11, 4, 5),
        VoltageMv = 3861,
        CurrentMa = 1004,
        CapacityMah = 1412.3m,
        BatteryTemperatureC = 29.4m,
        InternalResistanceMilliohm = 42,
        EnergyMwh = 5344,
        PowerMw = 3880,
    };

    #endregion

    #region Public Methods

    [Theory]
    [InlineData("English", "Charging", "3.86", "1.00 A", "1,412 mAh", "29.4 °C")]
    [InlineData("German", "Lädt", "3,86", "1,00 A", "1.412 mAh", "29,4 °C")]
    public void Update_Reading_FormatsValuesForLanguage(
        string language, string status, string voltage, string current, string capacity, string temperature)
    {
        var slot = new SlotViewModel(0, new Localizer(Enum.Parse<AppLanguage>(language)), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));

        slot.Update(CreateReading(Data));

        slot.Name.Should().Be("Slot 1");
        slot.Battery.Should().Be("Li-ion");
        slot.Kind.Should().Be(StatusKind.Charging);
        slot.Resistance.Should().Be("42 mΩ");
        slot.RunTime.Should().Be("11:04:05");
        slot.Energy.Should().Be(language == "German" ? "5,34 Wh" : "5.34 Wh");
        slot.Power.Should().Be(language == "German" ? "3,88 W" : "3.88 W");
        new[] { slot.Status, slot.Voltage, slot.Current, slot.Capacity, slot.Temperature }
            .Should().Equal(status, voltage, current, capacity, temperature);
    }

    [Fact]
    public void Update_Fahrenheit_ShowsUnitOfCharger()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));
        var before = slot.Temperature;

        slot.Update(CreateReading(Data with { TemperatureUnit = TemperatureUnit.Fahrenheit }));

        before.Should().Be("– °C");
        slot.Temperature.Should().Be("84.9 °F");
    }

    [Fact]
    public void Update_Frost_ShowsTemperatureBelowZero()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));

        slot.Update(CreateReading(Data with { BatteryTemperatureC = -4.6m, ChargerTemperatureC = -10 }));

        slot.Temperature.Should().Be("-4.6 °C");
        slot.ChargerTemperatureC.Should().Be(-10);
    }

    [Fact]
    public void Update_NoResistance_ShowsDash()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));

        slot.Update(CreateReading(Data with { InternalResistanceMilliohm = null }));

        slot.HasResistance.Should().BeFalse();
        slot.Resistance.Should().Be("– mΩ");
    }

    [Fact]
    public void Update_MissingAnswer_KeepsValuesAndReportsError()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));
        slot.Update(CreateReading(Data));

        slot.Update(new SlotReading(DateTimeOffset.UnixEpoch, 0, null, new ChargerTimeoutException("No answer.")));

        slot.HasError.Should().BeTrue();
        slot.Voltage.Should().Be("3.86");
    }

    [Fact]
    public void Update_StandbyWithOldVoltage_MutesVoltageAndPausesCurve()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));
        var stopped = Data with { BatteryType = BatteryType.NiMh, Status = SlotStatus.Standby, VoltageMv = 1441, IsLedOn = true };

        slot.Update(CreateReading(stopped));
        slot.Update(CreateReading(stopped, 1));
        slot.Update(CreateReading(stopped, 2));

        slot.Voltage.Should().Be("1.44");
        slot.IsVoltageOld.Should().BeTrue();
        slot.IsVoltageMuted.Should().BeTrue();
        slot.Curve.Should().BeNull();
    }

    [Fact]
    public void Update_VoltageChangesInStandby_ShowsItNormallyAndContinuesCurve()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));
        var stopped = Data with { BatteryType = BatteryType.NiMh, Status = SlotStatus.Standby, VoltageMv = 1441, IsLedOn = true };

        slot.Update(CreateReading(stopped));
        slot.Update(CreateReading(stopped with { VoltageMv = 1440 }, 1));
        slot.Update(CreateReading(stopped with { VoltageMv = 1440 }, 2));

        slot.IsVoltageOld.Should().BeFalse();
        slot.IsVoltageMuted.Should().BeFalse();
        slot.Curve.Should().NotBeNull();
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English), "No battery", "Standby")]
    [InlineData(nameof(AppLanguage.German), "Kein Akku", "Bereit")]
    public void Update_BatteryTakenOutAndInserted_ShowsNoVoltage(string language, string empty, string inserted)
    {
        var slot = new SlotViewModel(0, new Localizer(Enum.Parse<AppLanguage>(language)), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));
        var stopped = Data with { BatteryType = BatteryType.NiMh, Status = SlotStatus.Standby, VoltageMv = 1441 };

        slot.Update(CreateReading(stopped));
        slot.Update(CreateReading(stopped, 2));
        var whileEmpty = (slot.Status, slot.Voltage);
        slot.Update(CreateReading(stopped with { IsLedOn = true }, 3));

        whileEmpty.Should().Be((empty, "–"));
        (slot.Status, slot.Voltage).Should().Be((inserted, "–"));
        slot.IsVoltageOld.Should().BeFalse();
    }

    [Fact]
    public void Status_BeforeFirstReading_IsWaiting()
    {
        var slot = new SlotViewModel(3, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));

        slot.Status.Should().Be("Waiting");
        slot.Voltage.Should().Be("–");
        slot.RunTime.Should().Be("–");
    }

    [Fact]
    public void Status_UndocumentedCode_ShowsNumber()
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));

        slot.Update(CreateReading(Data with { Status = (SlotStatus)77 }));

        slot.Status.Should().Be("Unknown (77)");
        slot.Kind.Should().Be(StatusKind.Idle);
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English), "Check voltage")]
    [InlineData(nameof(AppLanguage.German), "Spannung prüfen")]
    public void Status_Code133_ShowsTheSameAsTheRealCharger(string language, string text)
    {
        var slot = new SlotViewModel(0, new Localizer(Enum.Parse<AppLanguage>(language)), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));

        slot.Update(CreateReading(Data with { Status = (SlotStatus)133 }));

        slot.Status.Should().Be(text);
        slot.Kind.Should().Be(StatusKind.Error);
    }

    [Fact]
    public void Text_EveryKnownStatus_HasOwnText()
    {
        var texts = Enum.GetValues<SlotStatus>().Select(status => status.Text).ToArray();

        texts.Should().OnlyHaveUniqueItems().And.NotContain(TextKey.StatusUnknown);
    }

    [Fact]
    public void Kind_Standby_DiffersFromUnknownStatus()
    {
        var standby = SlotStatus.Standby.Kind;
        var unknown = ((SlotStatus)77).Kind;

        standby.Should().Be(StatusKind.Standby);
        unknown.Should().Be(StatusKind.Idle);
    }

    [Fact]
    public void Kind_ErrorStatus_IsError()
    {
        var kinds = Enum.GetValues<SlotStatus>().Where(status => status.IsError).Select(status => status.Kind);

        kinds.Should().NotBeEmpty().And.AllBeEquivalentTo(StatusKind.Error);
    }

    #endregion

    #region Private Methods

    private static SlotReading CreateReading(LiveData data, int second = 0)
    {
        return new SlotReading(DateTimeOffset.UnixEpoch.AddSeconds(second), data.Slot, data, null);
    }

    #endregion
}
