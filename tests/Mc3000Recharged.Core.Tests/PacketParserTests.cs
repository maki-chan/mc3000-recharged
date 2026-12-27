using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Tests;

public sealed class PacketParserTests
{
    #region Public Methods

    [Fact]
    public void ParseLive_ValidFrame_DecodesAllFields()
    {
        var data = PacketParser.ParseLive(CreateLive());

        Assert.Equal(2, data.Slot);
        Assert.Equal(BatteryType.Eneloop, data.BatteryType);
        Assert.Equal(ChargeMode.Cycle, data.Mode);
        Assert.Equal(5, data.Cycle);
        Assert.Equal(SlotStatus.Discharge, data.Status);
        Assert.Equal(TimeSpan.FromSeconds(0x0E10), data.Elapsed);
        Assert.Equal(0x04D2, data.VoltageMv);
        Assert.Equal(0x01F4, data.CurrentMa);
        Assert.Equal(1234.7m, data.CapacityMah);
        Assert.Equal(25.3m, data.BatteryTemperatureC);
        Assert.Equal(42, data.InternalResistanceMilliohm);
        Assert.Equal(30.1m, data.ChargerTemperatureC);
        Assert.Equal(1500, data.EnergyMwh);
        Assert.Equal(617, data.PowerMw);
    }

    [Fact]
    public void ParseLive_WrongChecksum_ThrowsProtocolException()
    {
        var frame = CreateLive();
        frame[9] ^= 1;

        Assert.Throws<ProtocolException>(() => PacketParser.ParseLive(frame));
    }

    [Fact]
    public void ParseLive_InvalidSlot_ThrowsProtocolException()
    {
        var frame = CreateLive();
        frame[1] = 4;
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        Assert.Throws<ProtocolException>(() => PacketParser.ParseLive(frame));
    }

    [Theory]
    [InlineData(4, false, false)]
    [InlineData(0, false, false)]
    [InlineData(1, true, false)]
    [InlineData(3, true, false)]
    [InlineData(5, true, false)]
    [InlineData(127, true, false)]
    [InlineData(128, false, true)]
    [InlineData(139, false, true)]
    public void SlotStatus_AnyCode_IsClassified(byte status, bool working, bool error)
    {
        Assert.Equal(working, ((SlotStatus)status).IsWorking);
        Assert.Equal(error, ((SlotStatus)status).IsError);
    }

    [Fact]
    public void ParseSettings_ValidFrame_DecodesAllFields()
    {
        var report = PacketParser.ParseSettings(CreateSettings());

        Assert.Equal(1, report.Slot);
        Assert.True(report.IsBusy);
        Assert.Equal(1, report.TemperatureUnit);
        Assert.Equal(
            new SlotSettings
            {
                BatteryType = BatteryType.Eneloop,
                Mode = ChargeMode.Cycle,
                CapacityMah = 0x0708,
                ChargeCurrentMa = 0x0302,
                DischargeCurrentMa = 0x0201,
                DischargeCutoffMv = 0x0384,
                ChargeCutoffMv = 0x0672,
                ChargeEndCurrentMa = 0x0065,
                DischargeEndCurrentMa = 0x0066,
                Cycles = 7,
                ChargeRestMinutes = 8,
                DischargeRestMinutes = 9,
                CycleMode = CycleMode.DischargeChargeDischarge,
                DeltaPeakMv = 11,
                TrickleCurrentMa = 120,
                TrickleTime = TrickleTime.Rest,
                CutTemperatureC = 50,
                CutTimeMinutes = 0x0123,
                RestartVoltageMv = 0x0546,
            },
            report.Settings);
    }

    [Fact]
    public void ParseSettings_UnknownBatteryType_CanBeReadButNotWritten()
    {
        // Firmware 1.27 uses 9 for sodium-ion batteries.
        var frame = CreateSettings();
        frame[3] = 9;
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var settings = PacketParser.ParseSettings(frame).Settings;

        Assert.Equal(9, (byte)settings.BatteryType);
        Assert.Equal(["Battery type 9 is unknown."], SettingsValidator.Validate(settings));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(40)]
    [InlineData(63)]
    public void ParseSettings_WrongChecksum_ThrowsProtocolException(int damagedByte)
    {
        var frame = CreateSettings();
        frame[damagedByte] ^= 1;

        Assert.Throws<ProtocolException>(() => PacketParser.ParseSettings(frame));
    }

    [Fact]
    public void ParseSystem_ValidFrame_DecodesAllFields()
    {
        var info = PacketParser.ParseSystem(CreateSystem());

        Assert.True(info.IsMc3000);
        Assert.Equal("100083", info.DeviceType);
        Assert.Equal(new Version(1, 25), info.Firmware);
        Assert.Equal(3, info.Hardware);
        Assert.Equal([1, 2, 3, 4], info.SlotPrograms);
        Assert.Equal(7, info.UserInterfaceMode);
        Assert.Equal(1, info.TemperatureUnit);
        Assert.False(info.HidesLiFe);
        Assert.True(info.HidesNiZn);
        Assert.Equal(11, info.MinimumInput);
    }

    [Fact]
    public void ParseSystem_WrongChecksum_ThrowsProtocolException()
    {
        var frame = CreateSystem();
        frame[28]++;

        Assert.Throws<ProtocolException>(() => PacketParser.ParseSystem(frame));
    }

    [Theory]
    [InlineData(1, 11, false)]
    [InlineData(1, 12, true)]
    [InlineData(1, 25, true)]
    [InlineData(2, 0, true)]
    public void SupportsWriting_DifferentFirmware_RequiresVersion112(byte major, byte minor, bool supported)
    {
        Assert.Equal(supported, PacketParser.ParseSystem(CreateSystem(major, minor)).SupportsWriting);
    }

    [Fact]
    public void ParseMethods_AnswerToOtherRequest_ThrowProtocolException()
    {
        Assert.Throws<ProtocolException>(() => PacketParser.ParseSettings(CreateLive()));
        Assert.Throws<ProtocolException>(() => PacketParser.ParseLive(CreateSystem()));
        Assert.Throws<ProtocolException>(() => PacketParser.ParseSystem(CreateLive()));
        Assert.Throws<ProtocolException>(() => PacketParser.ParseLive(CreateLive().AsSpan(0, 63)));
    }

    #endregion

    #region Private Methods

    private static byte[] CreateLive()
    {
        var frame = new byte[64];

        // The battery temperature 0x80FD has its top bit set, which must be ignored.
        Convert.FromHexString("550206040502" + "0E10" + "04D2" + "01F4" + "04D2" + "80FD" + "002A" + "012D" + "05DC" + "0269" + "07")
            .CopyTo(frame, 0);
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        return frame;
    }

    private static byte[] CreateSettings()
    {
        var frame = new byte[64];
        Convert.FromHexString("5F0101060407080302020103840672006500660708030B0C0546320123010209").CopyTo(frame, 0);
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        return frame;
    }

    private static byte[] CreateSystem(byte major = 1, byte minor = 25)
    {
        var frame = new byte[64];
        Convert.FromHexString("5A0000010203040701010000000105" + "0B" + "313030303833").CopyTo(frame, 0);
        frame[27] = major;
        frame[28] = minor;
        frame[29] = 3;
        frame[31] = (byte)(256 - frame.AsSpan(16, 15).SumModulo256());

        return frame;
    }

    #endregion
}
