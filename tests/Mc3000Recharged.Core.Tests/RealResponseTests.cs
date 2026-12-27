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

        Assert.True(info.IsMc3000);
        Assert.Equal(new Version(1, 27), info.Firmware);
        Assert.True(info.SupportsWriting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ParseSettings_RealResponse_DecodesValidSettings(int slot)
    {
        var report = PacketParser.ParseSettings(RealResponses.Settings[slot]);

        Assert.Equal(slot, report.Slot);
        Assert.False(report.IsBusy);
        Assert.Equal(BatteryType.LiIon, report.Settings.BatteryType);
        Assert.Equal(1000, report.Settings.ChargeCurrentMa);
        Assert.Equal(4200, report.Settings.ChargeCutoffMv);
        Assert.Equal(100, report.Settings.ChargeEndCurrentMa);
        Assert.Equal(500, report.Settings.DischargeCurrentMa);
        Assert.Equal(3300, report.Settings.DischargeCutoffMv);
        Assert.Equal(500, report.Settings.DischargeEndCurrentMa);
        Assert.Equal(1, report.Settings.Cycles);
        Assert.Equal(45, report.Settings.CutTemperatureC);
        Assert.Equal(180, report.Settings.CutTimeMinutes);
        Assert.Equal(30, report.Settings.TrickleCurrentMa);
        Assert.Equal(SlotSettings.CapacityUnlimited, report.Settings.CapacityMah);
        Assert.Equal(SlotSettings.RestartOff, report.Settings.RestartVoltageMv);
        Assert.Empty(SettingsValidator.Validate(report.Settings));
    }

    [Theory]
    [InlineData(0, 228)]
    [InlineData(1, 230)]
    [InlineData(2, 230)]
    [InlineData(3, 232)]
    public void ParseLive_RealResponse_DecodesEmptySlot(int slot, int tenthsOfDegrees)
    {
        var data = PacketParser.ParseLive(RealResponses.Live[slot]);

        Assert.Equal(slot, data.Slot);
        Assert.Equal(SlotStatus.Standby, data.Status);
        Assert.Equal(0, data.VoltageMv);
        Assert.Equal(0, data.CurrentMa);
        Assert.Equal(tenthsOfDegrees / 10m, data.BatteryTemperatureC);
    }

    #endregion
}
