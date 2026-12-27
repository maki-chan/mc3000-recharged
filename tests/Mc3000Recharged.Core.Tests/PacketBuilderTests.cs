using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

public sealed class PacketBuilderTests
{
    #region Public Methods

    [Fact]
    public void ReadMethods_FirstSlot_MatchDocumentedFrames()
    {
        var live = PacketBuilder.ReadLive(0);
        var settings = PacketBuilder.ReadSettings(0);
        var system = PacketBuilder.ReadSystem();

        live.Should().Equal(CreateFrame("0F 04 55 00 00 55 FF FF"));
        settings.Should().Equal(CreateFrame("0F 04 5F 00 00 5F FF FF"));
        system.Should().Equal(CreateFrame("0F 04 5A 00 04 5E FF FF"));
    }

    [Fact]
    public void StartAllAndStopAll_NoArguments_MatchDocumentedFrames()
    {
        var start = PacketBuilder.StartAll();
        var stop = PacketBuilder.StopAll();

        start.Should().Equal(CreateFrame("0F 03 05 00 05 FF FF"));
        stop.Should().Equal(CreateFrame("0F 03 FE 00 FE FF FF"));
    }

    [Fact]
    public void ReadLive_LastSlot_IncludesSlotInChecksum()
    {
        var frame = PacketBuilder.ReadLive(3);

        frame.Should().Equal(CreateFrame("0F 04 55 00 03 58 FF FF"));
    }

    [Fact]
    public void WriteSettings_DocumentedSettings_MatchesDocumentedFrame()
    {
        var frame = PacketBuilder.WriteSettings(0, TestData.VectorSettings);

        frame.Should().Equal(
            CreateFrame("0F 20 11 00 00 00 07 D0 00 03 E8 01 F4 0B B8 10 68 00 64 00 FA 01 0A 0A 00 03 00 00 2D 00 B4 10 36 A0 FF FF"));
    }

    [Fact]
    public void WriteSettings_DifferentValues_WritesEveryFieldToItsPosition()
    {
        var settings = new SlotSettings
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
        };

        var frame = PacketBuilder.WriteSettings(2, settings);

        frame[4..33].Should().Equal(Convert.FromHexString("0206070804030202010384067200650066070809030B0C023201230546"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void SlotRequests_InvalidSlot_ThrowArgumentOutOfRangeException(int slot)
    {
        var readLive = () => PacketBuilder.ReadLive(slot);
        var readSettings = () => PacketBuilder.ReadSettings(slot);
        var writeSettings = () => PacketBuilder.WriteSettings(slot, TestData.VectorSettings);

        readLive.Should().ThrowExactly<ArgumentOutOfRangeException>();
        readSettings.Should().ThrowExactly<ArgumentOutOfRangeException>();
        writeSettings.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void WriteSettings_InvalidSettings_ThrowsSettingsRejectedException()
    {
        var settings = TestData.VectorSettings with { ChargeCutoffMv = 4300 };

        var act = () => PacketBuilder.WriteSettings(0, settings);

        act.Should().ThrowExactly<SettingsRejectedException>();
    }

    #endregion

    #region Private Methods

    /// <summary>All bytes after the given ones are zero.</summary>
    private static byte[] CreateFrame(string start)
    {
        var frame = new byte[64];
        Convert.FromHexString(start.Replace(" ", "")).CopyTo(frame, 0);

        return frame;
    }

    #endregion
}
