using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

public sealed class CurveReducerTests
{
    #region Public Methods

    [Fact]
    public void Reduce_NoReadings_ReturnsNothing()
    {
        var curve = Reduce(new SlotHistory(new TimeOrigin()), 0, 100);

        curve.Parts.Should().BeEmpty();
        curve.End.Should().BeNull();
    }

    [Fact]
    public void Reduce_StraightLine_KeepsOnlyItsEnds()
    {
        var history = ChartData.CreateHistory(Enumerable.Range(0, 101).Select(second => 1000 + (second * 10)));

        var curve = Reduce(history, 0, 100);

        curve.Parts.Should().ContainSingle().Which.Should().HaveCount(2);
        curve.FindY(0).Should().BeApproximately(500, 0.01f);
        curve.FindY(500).Should().BeApproximately(250, 0.01f);
        curve.FindY(1000).Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void Reduce_ManyReadings_HasFewPointsButKeepsShortPeak()
    {
        // Twelve hours with five readings per second would have as many.
        var history = ChartData.CreateHistory(Enumerable.Range(0, 216_000).Select(second => second == 100_001 ? 1900 : 1100 + (second % 3)));

        var curve = Reduce(history, 0, 216_000);
        var points = curve.Parts.Should().ContainSingle().Which;

        points.Count.Should().BeLessThan(4000);
        points.Min(point => point.Y).Should().BeApproximately(50, 0.1f);
        points.Select(point => point.X).Should().BeInAscendingOrder();
    }

    [Fact]
    public void Reduce_RoundedValues_AreDrawnWithoutStairs()
    {
        // The voltage rises by 1 mV every 100 seconds.
        var history = ChartData.CreateHistory(Enumerable.Range(0, 1001).Select(second => 1000 + (second / 100)));

        var curve = Reduce(history, 0, 1000, 1, 1.01);
        var points = curve.Parts.Should().ContainSingle().Which;

        // The middle of the second and the third stair, and halfway between them.
        curve.FindY(150).Should().BeApproximately(450, 1);
        curve.FindY(200).Should().BeApproximately(425, 1);
        curve.FindY(250).Should().BeApproximately(400, 1);
        points.Count.Should().BeLessThan(60);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Reduce_UnsteadyLastDigit_IsDrawnAsSmoothCurve(int seed)
    {
        // The voltage rises by 1 mV every 200 seconds, which are 20 pixels, but the last digit changes all the time.
        var random = new Random(seed);
        var history = ChartData.CreateHistory(
            Enumerable.Range(0, 3000).Select(second => (int)Math.Round(1000 + (second / 200d) + random.NextDouble() - 0.5)));

        var curve = Reduce(history, 1000, 2000, 1, 1.025);

        for (var x = 0; x <= 1000; x += 5)
        {
            curve.FindY(x).Should().BeApproximately(500 - (20 * (1000 + x) / 200f), 6);
        }

        FindLargestBend(curve).Should().BeLessThan(0.05);
    }

    [Theory]
    [InlineData(60, 1000)]
    [InlineData(300, 1000)]
    [InlineData(1000, 400)]
    [InlineData(2640, 1000)]
    [InlineData(2640, 1520)]
    [InlineData(6000, 700)]
    [InlineData(20_000, 1520)]
    public void Reduce_NoiseOfSeveralSteps_NeverCausesJumps(double span, float width)
    {
        // Five readings per second. The voltage rises by 1 mV every 100 seconds, and each reading is up to 2 mV away from it.
        const double interval = 0.2;
        var random = new Random(1);
        var history = new SlotHistory(new TimeOrigin());

        for (var index = 0; index < 100_000; index++)
        {
            var noise = (random.NextDouble() - random.NextDouble()) * 2;
            ChartData.Add(history, index * interval, (int)Math.Round(1300 + (index * interval / 100) + noise));
        }

        // The visible part moves by a few pixels each time, and has 60 mV like in the screenshot of the mistake.
        for (var move = 0; move < 40; move++)
        {
            var start = Math.Min(5000, 20_000 - span) + (move * span / 300);
            var lowest = span > 6000 ? 1.29 : 1.33;
            var area = new PlotArea(0, 0, width, 720, start, start + span, lowest, span > 6000 ? 1.51 : 1.39);
            var curve = new CurveReducer(history, Quantity.Voltage, area, history.Count).Reduce();

            foreach (var point in curve.Parts.Should().ContainSingle().Which.Where(point => point.X >= 0 && point.X <= area.GetX(history.Latest)))
            {
                var seconds = start + (point.X / width * span);
                point.Y.Should().BeApproximately(area.GetY(1.3 + (seconds / 100_000)), area.GetY(0) - area.GetY(0.001));
            }

            FindLargestJump(curve).Should().BeLessThan(1);
        }
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    [InlineData(4000)]
    public void Reduce_RealChangesInNoise_StaySharp(double span)
    {
        // A step by 10 mV at 5000 seconds, and a single reading that is 30 mV too high 20 seconds later.
        var random = new Random(1);
        var history = ChartData.CreateHistory(Enumerable.Range(0, 10_000).Select(
            second => 1400 + (second >= 5000 ? 10 : 0) + (second == 5020 ? 30 : 0) + random.Next(-1, 2)));
        var area = new PlotArea(0, 0, 1000, 500, 5000 - (span / 2), 5000 + (span / 2), 1.38, 1.46);

        var curve = new CurveReducer(history, Quantity.Voltage, area, history.Count).Reduce();

        // 1 mV is 6.25 pixels. Two readings, or one pixel before and after the step.
        var distance = Math.Max(1.5, 2 * span / 1000);
        curve.FindY(area.GetX(4999.5 - distance)).Should().BeApproximately(area.GetY(1.4), 8);
        curve.FindY(area.GetX(4999.5 + distance)).Should().BeApproximately(area.GetY(1.41), 8);
        curve.Parts[0].Min(point => point.Y).Should().BeApproximately(area.GetY(1.44), 8);
    }

    [Fact]
    public void Reduce_UnevenRoundedSteps_AreDrawnAsStraightLine()
    {
        // The voltage rises by 1.1 mV per reading, so it is rounded to 1 mV nine times and then to 2 mV.
        var history = ChartData.CreateHistory(Enumerable.Range(0, 100).Select(second => (int)(1000 + (second * 1.1))));

        var curve = Reduce(history, 20, 70, 1.02, 1.08);

        FindLargestBend(curve).Should().BeLessThan(0.02);
    }

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(400, 700)]
    public void Reduce_SmallDropAfterPeak_StaysVisible(double start, double end)
    {
        // The end of a charge: the voltage of a nickel battery falls by 5 mV, and then the charger switches off.
        var history = ChartData.CreateHistory(Enumerable.Range(0, 1000).Select(FindVoltage));

        var curve = Reduce(history, start, end, 1.4, 1.5);
        var peak = curve.Parts[0].Min(point => point.Y);
        var before = curve.FindY(GetX(598)).GetValueOrDefault();
        var after = curve.FindY(GetX(602)).GetValueOrDefault();

        // 1 mV is 5 pixels.
        peak.Should().BeInRange(98, 105);
        (before - peak).Should().BeGreaterThan(18);
        (after - before).Should().BeGreaterThan(150);

        float GetX(double second) => (float)((second - start) / (end - start) * 1000);

        static int FindVoltage(int second) => second switch
        {
            <= 500 => 1480 - ((500 - second) / 20),
            <= 600 => 1480 - ((second - 500) / 20),
            _ => 1440,
        };
    }

    [Fact]
    public void Reduce_AnyReadings_StaysCloseToEachOfThem()
    {
        // Slow and fast changes, noise, a peak and a step.
        var random = new Random(1);
        var history = ChartData.CreateHistory(Enumerable.Range(0, 1000).Select(
            second => (int)(1500 + (100 * Math.Sin(second / 90d)) + (second > 600 ? 200 : 0) + (second == 300 ? 50 : 0)) + random.Next(3)));

        var curve = Reduce(history, 0, 999);

        for (var index = 0; index < history.Count; index++)
        {
            // Two pixels at this scale.
            var y = 500 - ((history[Quantity.Voltage][index] - 1) * 500);
            curve.FindY((float)(history.GetTime(index) * 1000 / 999)).Should().BeApproximately(y, 2.1f);
        }
    }

    [Fact]
    public void Reduce_NewReadings_HardlyBendWhatIsAlreadyDrawn()
    {
        var random = new Random(1);
        var history = ChartData.CreateHistory(
            Enumerable.Range(0, 1200).Select(second => (int)Math.Round(1000 + (second / 100d) + (random.NextDouble() / 2))));
        var area = new PlotArea(0, 0, 1000, 500, 0, 1200, 1, 1.025);

        for (var count = 600; count < 1100; count += 10)
        {
            var before = new CurveReducer(history, Quantity.Voltage, area, count).Reduce();
            var after = new CurveReducer(history, Quantity.Voltage, area, count + 60).Reduce();

            for (var x = 0f; x < before.End.GetValueOrDefault().X; x += 10)
            {
                // 1 mV is 20 pixels.
                after.FindY(x).Should().BeApproximately(before.FindY(x).GetValueOrDefault(), 10);
            }
        }
    }

    [Fact]
    public void Reduce_LargeChange_StaysSteep()
    {
        var history = ChartData.CreateHistory(Enumerable.Repeat(1100, 500).Concat(Enumerable.Repeat(1900, 500)));

        var curve = Reduce(history, 0, 1000);

        curve.FindY(498).Should().BeApproximately(450, 0.1f);
        curve.FindY(501).Should().BeApproximately(50, 0.1f);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1_000_000)]
    public void Reduce_GapInReadings_HasTwoParts(double end)
    {
        var history = ChartData.CreateHistory(Enumerable.Range(1000, 50));
        history.Interrupt();
        ChartData.Add(history, end / 2, 1500);
        ChartData.Add(history, (end / 2) + 1, 1501);

        var curve = Reduce(history, 0, end);

        curve.Parts.Should().HaveCount(2);
        curve.FindY((float)(1000 * (49 + (end / 2)) / 2 / end)).Should().BeNull();
    }

    [Fact]
    public void Reduce_ConstantValueLongerThanVisible_IsCutAtTheEdges()
    {
        var history = ChartData.CreateHistory(Enumerable.Range(0, 5000).Select(second => 1500 + (second / 4990)));

        var curve = Reduce(history, 2000, 2010);

        curve.Parts.Should().ContainSingle().Which.Select(point => point.X).Should().Equal(-4, 1004);
        curve.FindY(500).Should().BeApproximately(250, 0.5f);
    }

    [Fact]
    public void Reduce_VisiblePartMoves_KeepsTheShape()
    {
        var random = new Random(1);
        var history = ChartData.CreateHistory(Enumerable.Range(0, 20_000).Select(_ => 1400 + random.Next(100)));

        // Moved by exactly 50 pixels.
        var before = Reduce(history, 5000, 10_000);
        var after = Reduce(history, 5250, 10_250);

        for (var x = 100; x < 900; x += 7)
        {
            after.FindY(x - 50).Should().BeApproximately(before.FindY(x).GetValueOrDefault(), 0.5f);
        }
    }

    [Theory]
    [InlineData(false, 0.1)]
    [InlineData(true, 1)]
    public void Reduce_ViewChangesALittle_CurveDoesNotTremble(bool isZooming, float tolerance)
    {
        // A quick charge of a nickel battery with pauses: hard corners, and stairs of 0.1 °C that are 10 to 60 pixels wide.
        var history = new SlotHistory(new TimeOrigin());

        for (var index = 0; index < 1500; index++)
        {
            var (phase, position) = (index / 250, index % 250 / 250d);
            var temperature = phase % 2 == 0 ? 23 + (2 * position * position) : 23 + (2 * Math.Exp(-position * 4));
            var data = ChartData.CreateData(phase % 2 == 0 ? 1400 : 1300) with { BatteryTemperatureC = Math.Round((decimal)temperature, 1) };
            history.Add(DateTimeOffset.UnixEpoch.AddSeconds(index * 0.2), data, VoltageState.Live);
        }

        foreach (var span in (double[])[300, 100, 30])
        {
            var before = ReduceStep(span, 0);

            for (var step = 1; step <= 100; step++)
            {
                var after = ReduceStep(span, step);

                foreach (var point in after.Curve.Parts.SelectMany(part => part).Where(point => point.X is > 10 and < 990))
                {
                    var x = before.Area.GetX(after.Area.Start + after.Area.GetDuration(point.X));
                    GetDistance(before.Curve, new SKPoint(x, point.Y)).Should().BeLessThan(tolerance);
                }

                before = after;
            }
        }

        (PlotArea Area, ReducedCurve Curve) ReduceStep(double span, int step)
        {
            // 0.1 % larger, or a third of a pixel further each time.
            var visible = isZooming ? span * Math.Pow(1.001, step) : span;
            var start = 150 - (visible / 2) + (isZooming ? 0 : step * span / 3000);
            var area = new PlotArea(0, 0, 1000, 500, start, start + visible, 22.8, 25.2);

            return (area, new CurveReducer(history, Quantity.Temperature, area, history.Count).Reduce());
        }
    }

    [Fact]
    public void Reduce_OnlyOneReading_KeepsIt()
    {
        var history = ChartData.CreateHistory([1500]);

        var curve = Reduce(history, 0, 100);

        curve.Parts.Should().ContainSingle().Which.Should().ContainSingle();
    }

    #endregion

    #region Private Methods

    /// <summary>Returns the shortest distance from a point to a curve.</summary>
    private static float GetDistance(ReducedCurve curve, SKPoint point)
    {
        return curve.Parts.SelectMany(part => part.Zip(part.Skip(1), GetLineDistance)).Min();

        float GetLineDistance(SKPoint first, SKPoint second)
        {
            var line = second - first;
            var position = (((point.X - first.X) * line.X) + ((point.Y - first.Y) * line.Y)) / line.LengthSquared;
            position = Math.Clamp(position, 0, 1);

            return SKPoint.Distance(point, first + new SKPoint(line.X * position, line.Y * position));
        }
    }

    /// <summary>Returns the largest difference in height between two points that are almost at the same position.</summary>
    private static double FindLargestJump(ReducedCurve curve)
    {
        return curve.Parts[0].Zip(curve.Parts[0].Skip(1))
            .Where(line => line.Second.X - line.First.X < 1)
            .Select(line => Math.Abs(line.Second.Y - line.First.Y))
            .DefaultIfEmpty()
            .Max();
    }

    /// <summary>Returns the largest change of the slope between two lines.</summary>
    private static double FindLargestBend(ReducedCurve curve)
    {
        var slopes = curve.Parts[0].Zip(curve.Parts[0].Skip(1), (first, second) => (second.Y - first.Y) / (second.X - first.X)).ToArray();

        return slopes.Zip(slopes.Skip(1), (first, second) => Math.Abs(second - first)).DefaultIfEmpty().Max();
    }

    /// <summary>The visible area is 1000 pixels wide and 500 pixels high.</summary>
    private static ReducedCurve Reduce(SlotHistory history, double start, double end, double lowest = 1, double highest = 2)
    {
        return new CurveReducer(history, Quantity.Voltage, new PlotArea(0, 0, 1000, 500, start, end, lowest, highest), history.Count).Reduce();
    }

    #endregion
}
