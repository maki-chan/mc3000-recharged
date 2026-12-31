using System.Globalization;
using Avalonia;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

public sealed class HistoryLimiterTests
{
    #region Constants

    private const int Megabyte = 1 << 20;

    /// <summary>Enough for more than 20 chunks.</summary>
    private const int Count = 90_000;

    #endregion

    #region Public Methods

    [Fact]
    public void Add_LimitReached_KeepsAllSlotsTogetherBelowIt()
    {
        var histories = Enumerable.Range(0, 4).Select(_ => new SlotHistory(new TimeOrigin())).ToArray();
        var limiter = new HistoryLimiter(histories, 2 * Megabyte);
        var highest = 0L;

        // The first slot has much more readings than the others.
        for (var second = 0; second < 40_000; second++)
        {
            foreach (var history in second % 10 == 0 ? histories : histories[..1])
            {
                ChartData.Add(history, second, GetVoltage(second));
            }

            highest = Math.Max(highest, histories.Sum(history => history.Bytes));
        }

        highest.Should().BeInRange(Megabyte, limiter.MaximumBytes);
        histories.Select(history => history.Latest).Should().Equal(39_999, 39_990, 39_990, 39_990);
        histories[0].GetBlockDuration(0).Should().NotBeNull();
        histories.Skip(1).Should().OnlyContain(history => history.GetBlockDuration(0) == null);
    }

    [Fact]
    public void MaximumBytes_Lowered_ThinsOutOldReadingsAtOnce()
    {
        var history = CreateHistory();
        var limiter = new HistoryLimiter([history], 100 * Megabyte);
        var before = history.Bytes;

        limiter.MaximumBytes = Megabyte;

        before.Should().BeGreaterThan(4 * Megabyte);
        history.Bytes.Should().BeLessThanOrEqualTo(Megabyte);
        history.Count.Should().Be(Count);
        history.GetBlockDuration(10).Should().BeGreaterThan(history.GetBlockDuration(Count / 2d) ?? 0);
        history.GetBlockDuration(Count - TimeChunk.Size).Should().BeNull();
        history.Find(Quantity.Voltage, Count - 100, 1).Mean.Should().Be(GetVoltage(Count - 100) / 1000f);
    }

    [Fact]
    public void MaximumBytes_TooLow_StopsAtTheSmallestSize()
    {
        var history = CreateHistory();

        var limiter = new HistoryLimiter([history, new SlotHistory(new TimeOrigin())], 1);
        ChartData.Add(history, Count, 1400);

        history.Bytes.Should().BeInRange(limiter.MaximumBytes, Megabyte);
        history.GetBlockDuration(0).Should().Be((1 << TimeChunk.LastLevel) - 1);
    }

    [Theory]
    [InlineData(0, Count)]
    [InlineData(20_000, 60_000)]
    [InlineData(29_000, 31_000)]
    [InlineData(29_900, 30_100)]
    public void Reduce_ThinnedOut_LooksAlmostTheSame(double start, double end)
    {
        var area = new PlotArea(0, 0, 1000, 500, start, end, 1.3, 1.6);
        var complete = CreateHistory();
        var history = CreateHistory();
        _ = new HistoryLimiter([history], 3 * Megabyte / 2);

        var expected = new CurveReducer(complete, Quantity.Voltage, area, complete.Count).Reduce();
        var curve = new CurveReducer(history, Quantity.Voltage, area, history.Count).Reduce();

        // Without the 2 pixels at the edges, where the curves may begin at different readings. A block has at most 1024 readings.
        history.GetBlockDuration(30_000).Should().BeGreaterThan(30);
        curve.Parts.Should().ContainSingle();
        curve.Parts[0].Min(point => point.Y).Should().BeApproximately(expected.Parts[0].Min(point => point.Y), 3);
        var differences = Enumerable.Range(2, 996).Select(x => Math.Abs((curve.FindY(x) - expected.FindY(x)) ?? float.NaN)).Order().ToArray();
        differences[differences.Length / 2].Should().BeLessThan(2);
    }

    [Fact]
    public void Reduce_ThinnedOut_KeepsLongGap()
    {
        var history = new SlotHistory(new TimeOrigin());

        for (var index = 0; index < Count; index++)
        {
            ChartData.Add(history, index < 20_000 ? index : index + 3600, GetVoltage(index));
        }

        _ = new HistoryLimiter([history], Megabyte);
        var area = new PlotArea(0, 0, 1000, 500, 10_000, 34_000, 1.3, 1.6);

        var curve = new CurveReducer(history, Quantity.Voltage, area, history.Count).Reduce();

        history.GetBlockDuration(5000).Should().NotBeNull();
        history.Find(Quantity.Voltage, 21_800, 10).IsEmpty.Should().BeTrue();
        curve.Parts.Should().HaveCount(2);
        curve.Parts[0].Max(point => point.X).Should().BeApproximately(area.GetX(20_000), 2);
        curve.Parts[1].Min(point => point.X).Should().BeApproximately(area.GetX(23_600), 2);
    }

    [Fact]
    public void Read_ThinnedOut_ShowsRangeAndItsDuration()
    {
        var history = CreateHistory();
        _ = new HistoryLimiter([history], 3 * Megabyte / 2);
        var model = new ChartModel(ChartData.Texts);
        model.Show([new ChartSlot(0, history)], keepsView: false);
        var frame = model.CreateFrame(new Size(1000, 600), new ChartColors(default, default, default, default, new Dictionary<Quantity, SKColor>(), []));

        var old = model.Read(frame, new Point(frame.GetArea(model.Slots[0], Quantity.Voltage).GetX(30_000), 300));
        var latest = model.Read(frame, new Point(frame.GetArea(model.Slots[0], Quantity.Voltage).GetX(Count - 100), 300));

        old?.BlockDuration.Should().MatchRegex("^0:(0[1-9]|1[0-7]):[0-5][0-9]$");
        old?.Slots[0].Values[0].Value.Highest.Should().Be(1.55f);
        latest?.BlockDuration.Should().BeNull();
        latest?.Slots[0].Values[0].Value.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(1.381f, 1.384f, "1.38 V")]
    [InlineData(1.381f, 1.386f, "1.38–1.39 V")]
    [InlineData(float.NaN, float.NaN, "– V")]
    public void FormatRange_Values_ShowsRangeOnlyIfItIsVisible(float lowest, float highest, string expected)
    {
        var block = ValueBlock.Merge(ValueBlock.FromValue(lowest), ValueBlock.FromValue(highest));

        var text = Quantity.Voltage.FormatRange(block, CultureInfo.InvariantCulture, TemperatureUnit.Celsius);

        text.Should().Be(expected);
    }

    [Fact]
    public void Bytes_EachLimit_IsTwiceTheOneBefore()
    {
        var sizes = Enum.GetValues<ChartMemory>().Select(memory => memory.Bytes);

        sizes.Should().Equal(67_108_864, 134_217_728, 268_435_456, 536_870_912, 1_073_741_824, 2_147_483_648, 4_294_967_296, 8_589_934_592);
    }

    #endregion

    #region Private Methods

    /// <summary>Rises slowly, with an unsteady last digit and a single peak of 1.55 V at 30,000 seconds.</summary>
    private static int GetVoltage(int second) => second == 30_000 ? 1550 : 1350 + (second / 1000) + (second * 7919 % 3) - 1;

    private static SlotHistory CreateHistory() => ChartData.CreateHistory(Enumerable.Range(0, Count).Select(GetVoltage));

    #endregion
}
