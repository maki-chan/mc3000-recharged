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
        AssertFrame("0F 04 55 00 00 55 FF FF", PacketBuilder.ReadLive(0));
        AssertFrame("0F 04 5F 00 00 5F FF FF", PacketBuilder.ReadSettings(0));
        AssertFrame("0F 04 5A 00 04 5E FF FF", PacketBuilder.ReadSystem());
    }

    [Fact]
    public void StartAllAndStopAll_NoArguments_MatchDocumentedFrames()
    {
        AssertFrame("0F 03 05 00 05 FF FF", PacketBuilder.StartAll());
        AssertFrame("0F 03 FE 00 FE FF FF", PacketBuilder.StopAll());
    }

    [Fact]
    public void ReadLive_LastSlot_IncludesSlotInChecksum()
    {
        AssertFrame("0F 04 55 00 03 58 FF FF", PacketBuilder.ReadLive(3));
    }

    [Fact]
    public void WriteSettings_DocumentedSettings_MatchesDocumentedFrame()
    {
        AssertFrame(
            "0F 20 11 00 00 00 07 D0 00 03 E8 01 F4 0B B8 10 68 00 64 00 FA 01 0A 0A 00 03 00 00 2D 00 B4 10 36 A0 FF FF",
            PacketBuilder.WriteSettings(0, TestData.VectorSettings));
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

        Assert.Equal(
            Convert.FromHexString("0206070804030202010384067200650066070809030B0C023201230546"),
            frame[4..33]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void SlotRequests_InvalidSlot_ThrowArgumentOutOfRangeException(int slot)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PacketBuilder.ReadLive(slot));
        Assert.Throws<ArgumentOutOfRangeException>(() => PacketBuilder.ReadSettings(slot));
        Assert.Throws<ArgumentOutOfRangeException>(() => PacketBuilder.WriteSettings(slot, TestData.VectorSettings));
    }

    [Fact]
    public void WriteSettings_InvalidSettings_ThrowsSettingsRejectedException()
    {
        Assert.Throws<SettingsRejectedException>(
            () => PacketBuilder.WriteSettings(0, TestData.VectorSettings with { ChargeCutoffMv = 4300 }));
    }

    #endregion

    #region Private Methods

    private static void AssertFrame(string expected, byte[] actual)
    {
        var padded = new byte[64];
        Convert.FromHexString(expected.Replace(" ", "")).CopyTo(padded, 0);
        Assert.Equal(padded, actual);
    }

    #endregion
}
