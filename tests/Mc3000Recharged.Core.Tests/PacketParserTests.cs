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
        var data = PacketParser.ParseLive(CreateLive(), TemperatureUnit.Celsius);

        data.Slot.Should().Be(2);
        data.BatteryType.Should().Be(BatteryType.Eneloop);
        data.Mode.Should().Be(ChargeMode.Cycle);
        data.Cycle.Should().Be(5);
        data.Status.Should().Be(SlotStatus.Discharge);
        data.Elapsed.Should().Be(TimeSpan.FromSeconds(0x0E10));
        data.VoltageMv.Should().Be(0x04D2);
        data.CurrentMa.Should().Be(0x01F4);
        data.CapacityMah.Should().Be(1234.7m);
        data.BatteryTemperatureC.Should().Be(-25.3m);
        data.InternalResistanceMilliohm.Should().Be(42);
        data.ChargerTemperatureC.Should().Be(30.1m);
        data.EnergyMwh.Should().Be(1500);
        data.PowerMw.Should().Be(617);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 1)]
    [InlineData(65534, 65534)]
    [InlineData(65535, null)]
    public void ParseLive_ResistanceNotMeasured_HasNoValue(int raw, int? expected)
    {
        var frame = CreateLive();
        frame.WriteUInt16(16, raw);
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var data = PacketParser.ParseLive(frame, TemperatureUnit.Celsius);

        data.InternalResistanceMilliohm.Should().Be(expected);
    }

    /// <summary>The LEDs are from a real charger with batteries in slots 1, 3 and 4. Later, the one in slot 3 was taken out.</summary>
    [Theory]
    [InlineData(0x0D, new[] { true, false, true, true })]
    [InlineData(0xD0, new[] { true, false, true, true })]
    [InlineData(0x58, new[] { true, false, true, true })]
    [InlineData(0x09, new[] { true, false, false, true })]
    [InlineData(0x90, new[] { true, false, false, true })]
    public void ParseLive_Leds_AreOnForSlotsWithBattery(byte leds, bool[] expected)
    {
        var frames = Enumerable.Range(0, 4).Select(slot =>
        {
            var frame = CreateLive();
            frame[1] = (byte)slot;
            frame[27] = leds;
            frame[63] = frame.AsSpan(0, 63).SumModulo256();

            return frame;
        });

        var areOn = frames.Select(frame => PacketParser.ParseLive(frame, TemperatureUnit.Celsius).IsLedOn);

        areOn.Should().Equal(expected);
    }

    [Theory]
    [InlineData(SlotStatus.Standby, 0x00, true)]
    [InlineData(SlotStatus.Standby, 0x01, false)]
    [InlineData(SlotStatus.Standby, 0x10, false)]
    [InlineData(SlotStatus.Charge, 0x00, false)]
    [InlineData(SlotStatus.Finished, 0x00, false)]
    [InlineData(SlotStatus.CheckVoltage, 0x00, false)]
    public void ParseLive_LedOff_OnlyMeansEmptyInStandby(SlotStatus status, byte leds, bool expected)
    {
        var frame = CreateLive();
        frame[1] = 0;
        frame[5] = (byte)status;
        frame[27] = leds;
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var data = PacketParser.ParseLive(frame, TemperatureUnit.Celsius);

        data.IsSlotEmpty.Should().Be(expected);
    }

    [Theory]
    [InlineData(320, 0)]
    [InlineData(710, 217)]
    [InlineData(2120, 1000)]
    public void ParseLive_Fahrenheit_ConvertsBothTemperaturesToCelsius(int tenthsOfDegrees, int expectedTenths)
    {
        var frame = CreateLive();
        frame.WriteUInt16(14, tenthsOfDegrees);
        frame.WriteUInt16(18, tenthsOfDegrees);
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var data = PacketParser.ParseLive(frame, TemperatureUnit.Fahrenheit);

        data.TemperatureUnit.Should().Be(TemperatureUnit.Fahrenheit);
        data.BatteryTemperatureC.Should().Be(expectedTenths / 10m);
        data.ChargerTemperatureC.Should().Be(expectedTenths / 10m);
    }

    [Theory]
    [InlineData(0x0000, 0)]
    [InlineData(0x0001, 1)]
    [InlineData(0x8001, -1)]
    [InlineData(0x802E, -46)]
    [InlineData(0x8064, -100)]
    [InlineData(0x044C, 1100)]
    public void ParseLive_TopBitOfTemperature_IsItsSign(int value, int expectedTenths)
    {
        var frame = CreateLive();
        frame.WriteUInt16(14, value);
        frame.WriteUInt16(18, value);
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var data = PacketParser.ParseLive(frame, TemperatureUnit.Celsius);

        data.BatteryTemperatureC.Should().Be(expectedTenths / 10m);
        data.ChargerTemperatureC.Should().Be(expectedTenths / 10m);
    }

    [Fact]
    public void ParseLive_WrongChecksum_ThrowsProtocolException()
    {
        var frame = CreateLive();
        frame[9] ^= 1;

        var act = () => PacketParser.ParseLive(frame, TemperatureUnit.Celsius);

        act.Should().ThrowExactly<ProtocolException>();
    }

    [Fact]
    public void ParseLive_InvalidSlot_ThrowsProtocolException()
    {
        var frame = CreateLive();
        frame[1] = 4;
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var act = () => PacketParser.ParseLive(frame, TemperatureUnit.Celsius);

        act.Should().ThrowExactly<ProtocolException>();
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
    public void SlotStatus_AnyCode_IsClassified(byte code, bool working, bool error)
    {
        var status = (SlotStatus)code;

        status.IsWorking.Should().Be(working);
        status.IsError.Should().Be(error);
    }

    [Fact]
    public void ParseSettings_ValidFrame_DecodesAllFields()
    {
        var report = PacketParser.ParseSettings(CreateSettings());

        report.Slot.Should().Be(1);
        report.IsBusy.Should().BeTrue();
        report.Settings.Should().Be(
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
                CutTemperature = 50,
                TemperatureUnit = TemperatureUnit.Fahrenheit,
                CutTimeMinutes = 0x0123,
                RestartVoltageMv = 0x0546,
            });
    }

    [Fact]
    public void ParseSettings_UnknownBatteryType_CanBeReadButNotWritten()
    {
        // Firmware 1.27 uses 9 for sodium-ion batteries.
        var frame = CreateSettings();
        frame[3] = 9;
        frame[63] = frame.AsSpan(0, 63).SumModulo256();

        var settings = PacketParser.ParseSettings(frame).Settings;
        var problems = SettingsValidator.Validate(settings);

        ((byte)settings.BatteryType).Should().Be(9);
        problems.Should().Equal("Battery type 9 is unknown.");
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

        var act = () => PacketParser.ParseSettings(frame);

        act.Should().ThrowExactly<ProtocolException>();
    }

    [Fact]
    public void ParseSystem_ValidFrame_DecodesAllFields()
    {
        var info = PacketParser.ParseSystem(CreateSystem());

        info.IsMc3000.Should().BeTrue();
        info.DeviceType.Should().Be("100083");
        info.Firmware.Should().Be(new Version(1, 25));
        info.Hardware.Should().Be(3);
        info.SlotPrograms.Should().Equal(1, 2, 3, 4);
        info.UserInterfaceMode.Should().Be(7);
        info.TemperatureUnit.Should().Be(TemperatureUnit.Fahrenheit);
        info.Beep.Should().Be(2);
        info.HidesLiFe.Should().BeFalse();
        info.HidesLiHv.Should().BeFalse();
        info.HidesEneloop.Should().BeFalse();
        info.HidesNiZn.Should().BeTrue();
        info.Display.Should().Be(5);
        info.MinimumInput.Should().Be(11);
    }

    [Theory]
    [InlineData(10, true, false, false, false)]
    [InlineData(11, false, true, false, false)]
    [InlineData(12, false, false, true, false)]
    [InlineData(13, false, false, false, true)]
    public void ParseSystem_OneBatteryTypeHidden_SetsOnlyItsProperty(int position, bool liFe, bool liHv, bool eneloop, bool niZn)
    {
        var frame = CreateSystem();
        frame.AsSpan(10, 4).Clear();
        frame[position] = 1;

        var info = PacketParser.ParseSystem(frame);

        info.HidesLiFe.Should().Be(liFe);
        info.HidesLiHv.Should().Be(liHv);
        info.HidesEneloop.Should().Be(eneloop);
        info.HidesNiZn.Should().Be(niZn);
    }

    [Fact]
    public void ParseSystem_WrongChecksum_ThrowsProtocolException()
    {
        var frame = CreateSystem();
        frame[28]++;

        var act = () => PacketParser.ParseSystem(frame);

        act.Should().ThrowExactly<ProtocolException>();
    }

    [Theory]
    [InlineData(1, 11, false)]
    [InlineData(1, 12, true)]
    [InlineData(1, 25, true)]
    [InlineData(2, 0, true)]
    public void SupportsWriting_DifferentFirmware_RequiresVersion112(byte major, byte minor, bool supported)
    {
        var info = PacketParser.ParseSystem(CreateSystem(major, minor));

        info.SupportsWriting.Should().Be(supported);
    }

    [Fact]
    public void ParseMethods_AnswerToOtherRequest_ThrowProtocolException()
    {
        var parseLiveAsSettings = () => PacketParser.ParseSettings(CreateLive());
        var parseSystemAsLive = () => PacketParser.ParseLive(CreateSystem(), TemperatureUnit.Celsius);
        var parseLiveAsSystem = () => PacketParser.ParseSystem(CreateLive());
        var parseShortenedLive = () => PacketParser.ParseLive(CreateLive().AsSpan(0, 63), TemperatureUnit.Celsius);

        parseLiveAsSettings.Should().ThrowExactly<ProtocolException>();
        parseSystemAsLive.Should().ThrowExactly<ProtocolException>();
        parseLiveAsSystem.Should().ThrowExactly<ProtocolException>();
        parseShortenedLive.Should().ThrowExactly<ProtocolException>();
    }

    [Fact]
    public void ParseSystem_OtherCommandWithValidChecksum_ThrowsProtocolException()
    {
        // The checksum of a system response does not cover the command.
        var frame = CreateSystem();
        frame[0] = 0x55;

        var act = () => PacketParser.ParseSystem(frame);

        act.Should().ThrowExactly<ProtocolException>();
    }

    [Fact]
    public void FindTemperatureUnit_AnyReport_OnlyTrustsCompleteResponses()
    {
        var damaged = CreateSettings();
        damaged[29] = 0;

        var units = new[] { CreateSettings(), CreateSystem(), CreateLive(), damaged, [], [0x5A] }
            .Select(report => PacketParser.FindTemperatureUnit(report));

        units.Should().Equal(TemperatureUnit.Fahrenheit, TemperatureUnit.Fahrenheit, null, null, null, null);
    }

    #endregion

    #region Private Methods

    private static byte[] CreateLive()
    {
        var frame = new byte[64];

        // The battery temperature 0x80FD has its top bit set, so it is below 0.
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
        Convert.FromHexString("5A0000010203040701020000000105" + "0B" + "313030303833").CopyTo(frame, 0);
        frame[27] = major;
        frame[28] = minor;
        frame[29] = 3;
        frame[31] = (byte)(256 - frame.AsSpan(16, 15).SumModulo256());

        return frame;
    }

    #endregion
}
