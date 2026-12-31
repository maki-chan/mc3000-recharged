using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.ChartTests;

public sealed class SlotHistoryTests
{
    #region Public Methods

    [Fact]
    public void Add_Reading_StoresAllQuantitiesInTheirUnits()
    {
        var history = new SlotHistory(new TimeOrigin());
        var changes = 0;
        history.Changed += (_, _) => changes++;

        ChartData.Add(history, 100, 3861);

        QuantityExtensions.Each.Select(quantity => history[quantity][0]).Should().Equal(3.861f, 1, 1946.5f, 27.5f);
        history.Latest.Should().Be(0);
        history.HasValues.Should().BeTrue();
        changes.Should().Be(1);
    }

    [Fact]
    public void Add_NothingChanges_KeepsOnlyTwoReadings()
    {
        var history = ChartData.CreateHistory(Enumerable.Repeat(1400, 1000).Append(1401));

        history.Count.Should().Be(3);
        history.GetTime(1).Should().Be(999);
        history.Latest.Should().Be(1000);
    }

    [Fact]
    public void Add_NoBattery_HasNoValues()
    {
        var history = new SlotHistory(new TimeOrigin());

        ChartData.Add(history, 0, 1400, VoltageState.NoBattery);

        history.HasValues.Should().BeFalse();
        QuantityExtensions.Each.Should().OnlyContain(quantity => float.IsNaN(history[quantity][0]));
    }

    [Theory]
    [InlineData(nameof(VoltageState.LastMeasured))]
    [InlineData(nameof(VoltageState.Unknown))]
    public void Add_OldVoltage_OnlyLeavesOutTheVoltage(string state)
    {
        var history = new SlotHistory(new TimeOrigin());

        ChartData.Add(history, 0, 1400, Enum.Parse<VoltageState>(state));

        history[Quantity.Voltage][0].Should().Be(float.NaN);
        history[Quantity.Temperature][0].Should().Be(27.5f);
    }

    [Theory]
    [InlineData(true, 30)]
    [InlineData(false, 62)]
    public void Find_GapBetweenReadings_IsMissing(bool isInterrupted, int second)
    {
        var history = ChartData.CreateHistory([1400, 1400]);

        if (isInterrupted)
        {
            history.Interrupt();
        }

        ChartData.Add(history, second, 1500);

        GetValue(history, 0, 0.1).Should().Be(1.4f);
        GetValue(history, second / 2d, 0.1).Should().BeNull();
        GetValue(history, second, 0.1).Should().Be(1.5f);
    }

    [Fact]
    public void Find_FastSimulation_HasNoGaps()
    {
        var history = new SlotHistory(new TimeOrigin());
        Enumerable.Range(0, 5).ToList().ForEach(index => ChartData.Add(history, index * 100, 1400 + index));

        var values = Enumerable.Range(0, 4).Select(index => GetValue(history, (index * 100) + 50, 1));

        values.Should().NotContainNulls();
    }

    [Fact]
    public void Find_BetweenReadings_IsTheClosestReading()
    {
        var history = ChartData.CreateHistory([1400, 1411, 1423, 2000]);

        var values = new[] { 0.4, 0.6, 1.4, 1.6, 3.4 }.Select(second => GetValue(history, second, 1.5));

        values.Should().Equal(1.4f, 1.411f, 1.411f, 1.423f, 2f);
    }

    [Theory]
    [InlineData(1.4, 1.411f)]
    [InlineData(9.6, 1.5f)]
    [InlineData(5, null)]
    public void Find_NextToGap_IsTheReadingWithinTolerance(double second, float? expected)
    {
        var history = ChartData.CreateHistory([1400, 1411]);
        history.Interrupt();
        ChartData.Add(history, 10, 1500);

        var value = GetValue(history, second, 0.5);

        value.Should().Be(expected);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Find_OutsideOfReadings_IsMissing(double second)
    {
        var history = ChartData.CreateHistory([1400, 1500]);

        var value = GetValue(history, second, 0.1);

        value.Should().BeNull();
    }

    #endregion

    #region Private Methods

    private static float? GetValue(SlotHistory history, double second, double tolerance)
    {
        var block = history.Find(Quantity.Voltage, second, tolerance);

        return block.IsEmpty ? null : block.Mean;
    }

    #endregion
}
