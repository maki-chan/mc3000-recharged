using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

/// <summary>Decodes what a real charger has sent. The slots were empty and no program was running.</summary>
public sealed class RealResponseTests
{
    #region Public Methods

    [Fact]
    public void ParseSystem_RealResponse_IsAcceptedAlthoughLastByteIsNoChecksum()
    {
        var info = PacketParser.ParseSystem(RealResponses.System);

        info.IsMc3000.Should().BeTrue();
        info.Firmware.Should().Be(new Version(1, 27));
        info.SupportsWriting.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ParseSettings_RealResponse_DecodesValidSettings(int slot)
    {
        var report = PacketParser.ParseSettings(RealResponses.Settings[slot]);
        var problems = SettingsValidator.Validate(report.Settings);

        report.Slot.Should().Be(slot);
        report.IsBusy.Should().BeFalse();
        report.Settings.BatteryType.Should().Be(BatteryType.LiIon);
        report.Settings.ChargeCurrentMa.Should().Be(1000);
        report.Settings.ChargeCutoffMv.Should().Be(4200);
        report.Settings.ChargeEndCurrentMa.Should().Be(100);
        report.Settings.DischargeCurrentMa.Should().Be(500);
        report.Settings.DischargeCutoffMv.Should().Be(3300);
        report.Settings.DischargeEndCurrentMa.Should().Be(500);
        report.Settings.Cycles.Should().Be(1);
        report.Settings.CutTemperature.Should().Be(45);
        report.Settings.TemperatureUnit.Should().Be(TemperatureUnit.Celsius);
        report.Settings.CutTimeMinutes.Should().Be(180);
        report.Settings.TrickleCurrentMa.Should().Be(30);
        report.Settings.CapacityMah.Should().Be(SlotSettings.CapacityUnlimited);
        report.Settings.RestartVoltageMv.Should().Be(SlotSettings.RestartOff);
        problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 228)]
    [InlineData(1, 230)]
    [InlineData(2, 230)]
    [InlineData(3, 232)]
    public void ParseLive_RealResponse_DecodesEmptySlot(int slot, int tenthsOfDegrees)
    {
        var data = PacketParser.ParseLive(RealResponses.Live[slot], TemperatureUnit.Celsius);

        data.Slot.Should().Be(slot);
        data.Status.Should().Be(SlotStatus.Standby);
        data.VoltageMv.Should().Be(0);
        data.CurrentMa.Should().Be(0);
        data.BatteryTemperatureC.Should().Be(tenthsOfDegrees / 10m);
    }

    #endregion
}
