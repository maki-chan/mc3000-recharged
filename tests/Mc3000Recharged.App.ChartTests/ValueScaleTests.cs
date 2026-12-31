using System.Globalization;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using ScottPlot;

namespace Mc3000Recharged.App.ChartTests;

public sealed class ValueScaleTests
{
    #region Public Methods

    [Theory]
    [InlineData(nameof(Quantity.Current), 0.98, 1.0, 1.2)]
    [InlineData(nameof(Quantity.Current), 0, 0, 0.3)]
    [InlineData(nameof(Quantity.Current), 0, 2.9, 3)]
    [InlineData(nameof(Quantity.Capacity), 100, 1946, 2400)]
    [InlineData(nameof(Quantity.Capacity), 0, 0, 60)]
    [InlineData(nameof(Quantity.Temperature), 23, 41, 60)]
    [InlineData(nameof(Quantity.Temperature), 23, 61, 120)]
    public void Fit_OtherQuantities_BeginAtZeroWithRoundEnd(string quantity, double lowest, double highest, double expected)
    {
        var scale = new ValueScale(Enum.Parse<Quantity>(quantity));

        scale.Fit(lowest, highest);

        scale.Range.Lowest.Should().Be(0);
        scale.Range.Highest.Should().BeApproximately(expected, 1e-9);
        scale.Range.Span.Should().BeApproximately(6 * scale.Range.Step, 1e-9);
    }

    [Theory]
    [InlineData(-0.1, 25, -10, 50)]
    [InlineData(-12, 25, -20, 40)]
    [InlineData(-35, -5, -40, 20)]
    [InlineData(-15, 48, -20, 100)]
    [InlineData(0, 25, 0, 60)]
    public void Fit_Temperature_GoesBelowZeroIfNecessary(double lowest, double highest, double expectedLowest, double expectedHighest)
    {
        var scale = new ValueScale(Quantity.Temperature);

        scale.Fit(lowest, highest);

        scale.Range.Lowest.Should().BeApproximately(expectedLowest, 1e-9);
        scale.Range.Highest.Should().BeApproximately(expectedHighest, 1e-9);
    }

    [Theory]
    [InlineData(73, 106, 0, 120)]
    [InlineData(73, 142, 0, 180)]
    [InlineData(10, 77, 0, 120)]
    [InlineData(-4, 77, -20, 100)]
    public void Fit_Fahrenheit_BeginsAtZeroUnlessItIsColder(double lowest, double highest, double expectedLowest, double expectedHighest)
    {
        var scale = new ValueScale(Quantity.Temperature) { TemperatureUnit = TemperatureUnit.Fahrenheit };

        scale.Fit(lowest, highest);

        scale.Range.Lowest.Should().BeApproximately(expectedLowest, 1e-9);
        scale.Range.Highest.Should().BeApproximately(expectedHighest, 1e-9);
    }

    [Theory]
    [InlineData(nameof(Quantity.Current))]
    [InlineData(nameof(Quantity.Capacity))]
    public void Fit_OtherQuantityBelowZero_StillBeginsAtZero(string quantity)
    {
        var scale = new ValueScale(Enum.Parse<Quantity>(quantity));

        scale.Fit(-5, 1);

        scale.Range.Lowest.Should().Be(0);
    }

    // The axis goes from -20 to 40 °C, so 0 is at one third.
    [Theory]
    [InlineData(2 / 3d, 1, -10, 20)]
    [InlineData(1 / 6d, 0, -10, 20)]
    [InlineData(1, 2 / 3d, -40, 80)]
    [InlineData(0, 100, -66.666667, 133.333333)]
    public void Drag_TemperatureBelowZero_StretchesInBothDirections(double start, double end, double expectedLowest, double expectedHighest)
    {
        var scale = new ValueScale(Quantity.Temperature);
        scale.Fit(-12, 25);

        scale.BeginDrag(start);
        scale.Drag(end);

        scale.Range.Lowest.Should().BeApproximately(expectedLowest, 1e-6);
        scale.Range.Highest.Should().BeApproximately(expectedHighest, 1e-6);
    }

    [Theory]
    [InlineData(1.325, 1.53, 1.3, 1.6)]
    [InlineData(1.43, 1.431, 1.43, 1.49)]
    [InlineData(1.39, 1.62, 1.35, 1.65)]
    [InlineData(0.02, 4.2, 0, 4.8)]
    [InlineData(1.27, 4.14, 1.2, 4.8)]
    [InlineData(1.99, 7.95, 0, 12)]
    public void Fit_Voltage_FollowsTheValues(double lowest, double highest, double expectedLowest, double expectedHighest)
    {
        var scale = new ValueScale(Quantity.Voltage);

        scale.Fit(lowest, highest);

        scale.Range.Lowest.Should().BeApproximately(expectedLowest, 1e-9);
        scale.Range.Highest.Should().BeApproximately(expectedHighest, 1e-9);
    }

    [Fact]
    public void Drag_Capacity_StretchesFromZeroUntilReset()
    {
        var scale = new ValueScale(Quantity.Capacity);
        scale.Fit(0, 2400);

        // The value that was in the middle is now at the top.
        scale.BeginDrag(0.5);
        scale.Drag(1);
        scale.EndDrag();
        var stretched = scale.Range;
        scale.Fit(0, 5000);
        var afterFit = scale.Range;
        scale.Reset();

        stretched.Lowest.Should().Be(0);
        stretched.Highest.Should().BeApproximately(1200, 1e-6);
        afterFit.Should().Be(stretched);
        scale.IsAutomatic.Should().BeTrue();
        scale.Range.Highest.Should().Be(6000);
    }

    [Theory]
    [InlineData(-5, 24_000)]
    [InlineData(1000, 10)]
    public void Drag_FarAway_StaysWithinLimits(double position, double expected)
    {
        var scale = new ValueScale(Quantity.Capacity);
        scale.Fit(0, 2400);

        scale.BeginDrag(1);
        scale.Drag(position);

        scale.Range.Highest.Should().BeApproximately(expected, 1e-6);
    }

    // The axis goes from 1.3 to 1.6 V.
    [Theory]
    [InlineData(1, 0.75, 1.15, 1.75)]
    [InlineData(0, 0.25, 1.15, 1.75)]
    [InlineData(0.75, 1, 1.375, 1.525)]
    [InlineData(0.25, 0, 1.375, 1.525)]
    [InlineData(1, 0.5, 0.7, 2.2)]
    [InlineData(1, 100, 1.445, 1.455)]
    public void Drag_Voltage_StretchesAroundTheMiddle(double start, double end, double expectedLowest, double expectedHighest)
    {
        var scale = new ValueScale(Quantity.Voltage);
        scale.Fit(1.325, 1.53);

        scale.BeginDrag(start);
        scale.Drag(end);

        scale.Range.Lowest.Should().BeApproximately(expectedLowest, 1e-9);
        scale.Range.Highest.Should().BeApproximately(expectedHighest, 1e-9);
    }

    [Fact]
    public void Drag_VoltageStretchedBelowZero_OnlyGoesOnAbove()
    {
        var scale = new ValueScale(Quantity.Voltage);
        scale.Fit(0.32, 0.58);

        // From 0.3 to 0.6 V, and then five times as much.
        scale.BeginDrag(1);
        scale.Drag(0.5);

        scale.Range.Lowest.Should().Be(0);
        scale.Range.Highest.Should().BeApproximately(1.2, 1e-9);
    }

    [Fact]
    public void Drag_NotMoved_StaysAutomatic()
    {
        var scale = new ValueScale(Quantity.Voltage);

        scale.BeginDrag(0.5);
        scale.Drag(0.5);
        scale.EndDrag();
        scale.Drag(0.8);

        scale.IsAutomatic.Should().BeTrue();
    }

    [Theory]
    [InlineData(nameof(Quantity.Voltage), 1.21, 3.86, 1, 4, 1)]
    [InlineData(nameof(Quantity.Voltage), 1.27, 4.13, 0, 4.5, 1.5)]
    [InlineData(nameof(Quantity.Voltage), 1.42, 1.42, 1.42, 1.48, 0.02)]
    [InlineData(nameof(Quantity.Current), 0, 1, 0, 1.2, 0.4)]
    [InlineData(nameof(Quantity.Capacity), 0, 1946, 0, 2400, 800)]
    [InlineData(nameof(Quantity.Temperature), 23, 42, 0, 60, 20)]
    public void Fit_StackedField_HasFewerSteps(string quantity, double lowest, double highest, double first, double last, double step)
    {
        var scale = new ValueScale(Enum.Parse<Quantity>(quantity)) { StepCount = ValueScale.StackedStepCount };

        scale.Fit(lowest, highest);

        scale.Range.Lowest.Should().BeApproximately(first, 1e-9);
        scale.Range.Highest.Should().BeApproximately(last, 1e-9);
        scale.Range.Step.Should().BeApproximately(step, 1e-9);
    }

    [Fact]
    public void StepCount_ChangesAfterDragging_KeepsTheRangeOfTheUser()
    {
        var scale = new ValueScale(Quantity.Capacity);
        scale.Fit(0, 1100);
        scale.BeginDrag(1);
        scale.Drag(0.5);
        scale.EndDrag();
        var before = scale.Range;

        scale.StepCount = ValueScale.StackedStepCount;

        (scale.Range.Lowest, scale.Range.Highest).Should().Be((before.Lowest, before.Highest));
        scale.Range.Step.Should().BeGreaterThan(before.Step);
    }

    [Theory]
    [InlineData(nameof(Quantity.Voltage), 0.05, 1.3, 1.6, 500, "1,30", "1,60", 7)]
    [InlineData(nameof(Quantity.Voltage), 1, 0, 6, 500, "0,00", "6,00", 7)]
    [InlineData(nameof(Quantity.Current), 0.2, 0, 1.2, 500, "0,0", "1,2", 7)]
    [InlineData(nameof(Quantity.Current), 0.05, 0, 0.3, 500, "0,00", "0,30", 7)]
    [InlineData(nameof(Quantity.Capacity), 400, 0, 2400, 500, "0", "2.400", 7)]
    [InlineData(nameof(Quantity.Voltage), 0.05, 1.31, 1.61, 500, "1,35", "1,60", 6)]
    [InlineData(nameof(Quantity.Current), 0.4, 0, 1.2, 45, "0,0", "1,2", 4)]
    [InlineData(nameof(Quantity.Current), 0.4, 0, 1.2, 35, "0,0", "1,2", 2)]
    public void Regenerate_ValueTicks_HaveRoundValuesWithEnoughDecimals(
        string quantity, double step, double lowest, double highest, double height, string first, string last, int count)
    {
        using var paint = Paint.NewDisposablePaint();
        var ticks = new ValueTicks(Enum.Parse<Quantity>(quantity), step, height, CultureInfo.GetCultureInfo("de-DE"));

        ticks.Regenerate(new CoordinateRange(lowest, highest), Edge.Left, new PixelLength(500), paint, new LabelStyle());

        ticks.Ticks.Should().HaveCount(count);
        ticks.Ticks[0].Label.Should().Be(first);
        ticks.Ticks[^1].Label.Should().Be(last);
    }

    #endregion
}
