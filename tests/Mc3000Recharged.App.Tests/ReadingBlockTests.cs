using Mc3000Recharged.App.Recordings;

namespace Mc3000Recharged.App.Tests;

public sealed class ReadingBlockTests
{
    #region Fields

    /// <summary>With negative temperatures, a missing measurement, and values that go up and down.</summary>
    private static readonly RecordedReading[] Readings =
    [
        new()
        {
            TimeMs = 0,
            Step = 0,
            ElapsedSeconds = 1,
            VoltageMv = 1320,
            CurrentMa = 500,
            CapacityMah = 0.1m,
            EnergyMwh = 1,
            PowerMw = 660,
            BatteryTemperatureC = -0.5m,
            ChargerTemperatureC = 24.9m,
        },
        new()
        {
            TimeMs = 1003,
            Step = 1,
            IsAfterGap = true,
            ElapsedSeconds = 65535,
            VoltageMv = 900,
            CurrentMa = 0,
            CapacityMah = 1921.4m,
            EnergyMwh = 2420,
            PowerMw = 0,
            BatteryTemperatureC = 31.2m,
            ChargerTemperatureC = -10,
            ResistanceMilliohm = 0,
        },
        new()
        {
            TimeMs = 10_000_000_000,
            Step = 2,
            ElapsedSeconds = 0,
            VoltageMv = 4350,
            CurrentMa = 3000,
            CapacityMah = 0,
            EnergyMwh = 0,
            PowerMw = 13050,
            BatteryTemperatureC = 70,
            ChargerTemperatureC = 60,
            ResistanceMilliohm = 61,
        },
    ];

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decode_EncodedReadings_ReturnsTheSame(bool isCompressed)
    {
        var bytes = ReadingBlock.Encode(Readings, isCompressed);

        var readings = ReadingBlock.Decode(bytes);

        readings.Should().Equal(Readings);
    }

    [Fact]
    public void Encode_ManyReadings_CompressesThem()
    {
        var readings = Enumerable.Range(0, 4096)
            .Select(index => Readings[0] with { TimeMs = index * 1000, ElapsedSeconds = index, VoltageMv = 1320 + (index / 100) })
            .ToArray();

        var bytes = ReadingBlock.Encode(readings, isCompressed: true);

        bytes.Length.Should().BeLessThan(ReadingBlock.Encode(readings, isCompressed: false).Length / 10);
        ReadingBlock.Decode(bytes).Should().Equal(readings);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0 })]
    [InlineData(new byte[] { 0, 5, 1, 1, 1, 1, 1, 1 })]
    [InlineData(new byte[] { 0, 255, 255, 255, 255, 7 })]
    [InlineData(new byte[] { 0, 255, 255, 255, 255, 255, 255 })]
    [InlineData(new byte[] { 1, 1, 2, 3 })]
    [InlineData(new byte[] { 9, 0 })]
    public void Decode_DamagedBytes_Throws(byte[] bytes)
    {
        var act = () => ReadingBlock.Decode(bytes);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    #endregion
}
