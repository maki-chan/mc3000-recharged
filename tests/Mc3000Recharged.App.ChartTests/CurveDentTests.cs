using AwesomeAssertions.Execution;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Simulation;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>
/// Compares the smooth curves with the readings of a complete simulated program, especially next to a pause. A curve may not have a dent
/// that is not in the readings, no matter how far the user zooms in.
/// </summary>
public sealed class CurveDentTests
{
    #region Constants

    private const int SlotCount = 4;

    /// <summary>The simulated charger runs this many times faster, like in the screenshots of the mistake.</summary>
    private const int Speed = 120;

    /// <summary>The duration of all readings in seconds.</summary>
    private const int Duration = 300;

    /// <summary>When the first pause of the third slot begins, in seconds.</summary>
    private const int Pause = 40;

    private const int Width = 1100;
    private const int Height = 400;

    /// <summary>More than the distance from a line to the middle of the pixels.</summary>
    private const float Tolerance = 1.5f;

    /// <summary>A larger change is a jump for sure, in steps of the charger.</summary>
    private const double Jump = 6.5;

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(0.2)]
    [InlineData(1)]
    public async Task Reduce_AnyZoomNextToAPause_HasNoDents(double interval)
    {
        const double zoomFactor = 1.15;
        var (histories, changes) = await ReadAsync(interval);
        using var scope = new AssertionScope();

        foreach (var (slot, time) in changes)
        {
            foreach (var quantity in QuantityExtensions.Each)
            {
                var values = ReadValues(histories[slot], quantity);
                var (lowest, highest) = (values.Min(value => value.Value), values.Max(value => value.Value));
                var margin = Math.Max((highest - lowest) / 10, quantity.Resolution);

                for (var span = (double)Duration; span > 3; span /= zoomFactor)
                {
                    var area = new PlotArea(0, 0, Width, Height, time - (span / 2), time + (span / 2), lowest - margin, highest + margin);
                    CheckCurve(histories[slot], quantity, area, $"slot {slot + 1}, {quantity}, {span:F1} s around {time:F1} s");
                }
            }
        }
    }

    /// <summary>The four parts of the curve in which the mistake was found, in simulated seconds before and after the pause.</summary>
    [Theory]
    [InlineData(425, 155)]
    [InlineData(455, 185)]
    [InlineData(520, 230)]
    [InlineData(575, 270)]
    public async Task Reduce_VoltageFallsBeforePause_GoesThroughBothValues(double before, double after)
    {
        var (histories, _) = await ReadAsync(0.2);
        var history = histories[2];
        var area = new PlotArea(0, 0, 1216, 575, Pause - (before / Speed), Pause + (after / Speed), 1.44, 1.5);

        CheckCurve(history, Quantity.Voltage, area, "of the pause");

        var values = ReadValues(history, Quantity.Voltage);
        var first = values.FindIndex(value => value.Time >= Pause - 0.01);
        (values[first - 1].Value - values[first].Value).Should().BeGreaterThan(Jump * Quantity.Voltage.Resolution);
        var points = new CurveReducer(history, Quantity.Voltage, area, history.Count).Reduce().Parts.SelectMany(part => part).ToList();
        points.Where(point => point.X > area.GetX(values[first].Time)).Should().OnlyContain(point => Math.Abs(point.Y - area.GetY(values[first].Value)) < 0.1);
    }

    #endregion

    #region Private Methods

    /// <summary>Reads all slots of a simulated charger, and also returns when the state of each slot changes.</summary>
    private static async Task<(SlotHistory[] Histories, List<(int Slot, double Time)> Changes)> ReadAsync(double interval)
    {
        var clock = new TestClock();
        await using var charger = SimulatedCharger.CreateDemo(new SimulatedChargerOptions { TimeProvider = clock });
        await using var client = await Mc3000Client.ConnectAsync(charger);
        var histories = Enumerable.Range(0, SlotCount).Select(_ => new SlotHistory(new TimeOrigin())).ToArray();
        var changes = new List<(int, double)>();
        var states = new SlotStatus?[SlotCount];

        for (var index = 0; index < Duration / interval; index++)
        {
            clock.Advance(Speed * interval);

            for (var slot = 0; slot < SlotCount; slot++)
            {
                var data = await client.ReadLiveAsync(slot);
                histories[slot].Add(DateTimeOffset.UnixEpoch.AddSeconds(index * interval), data, VoltageState.Live);

                if (states[slot] is { } state && state != data.Status)
                {
                    changes.Add((slot, index * interval));
                }

                states[slot] = data.Status;
            }
        }

        return (histories, changes);
    }

    private static List<(double Time, double Value)> ReadValues(SlotHistory history, Quantity quantity)
    {
        return [.. Enumerable.Range(0, history.Count).Select(index => (history.GetTime(index), (double)history[quantity][index]))];
    }

    private static void CheckCurve(SlotHistory history, Quantity quantity, PlotArea area, string place)
    {
        // Readings just outside of the picture also have an effect on the curve.
        const int margin = 150;
        const int surroundings = 400;
        var curve = new CurveReducer(history, quantity, area, history.Count).Reduce();
        var points = curve.Parts.SelectMany(part => part).Where(point => point.X is > margin and < Width - margin).ToList();
        var readings = ReadValues(history, quantity)
            .Select(value => new SKPoint(area.GetX(value.Time), area.GetY(value.Value)))
            .Where(reading => reading.X is > -surroundings and < Width + surroundings)
            .ToList();

        CountTurns(points, Tolerance).Should().BeLessThanOrEqualTo(CountTurns(readings, 0.01f), "of {0}", place);

        var jump = Jump * (area.GetY(0) - area.GetY(quantity.Resolution));

        for (var index = 1; index < readings.Count; index++)
        {
            var (before, after) = (readings[index - 1], readings[index]);

            if (before.X > 0 && after.X < Width && after.X - before.X > 1 && Math.Abs(after.Y - before.Y) > jump)
            {
                GetDistance(curve, before).Should().BeLessThan(Tolerance, "of {0}", place);
                GetDistance(curve, after).Should().BeLessThan(Tolerance, "of {0}", place);
            }
        }
    }

    /// <summary>Counts how often a line turns up or down by more than a height in pixels.</summary>
    private static int CountTurns(List<SKPoint> points, float minimum)
    {
        var (count, direction) = (0, 0);
        var (lowest, highest) = (float.MaxValue, float.MinValue);

        foreach (var y in points.Select(point => point.Y))
        {
            (lowest, highest) = (Math.Min(lowest, y), Math.Max(highest, y));

            if (direction >= 0 && highest - y > minimum)
            {
                count += direction;
                (direction, lowest) = (-1, y);
            }
            else if (direction <= 0 && y - lowest > minimum)
            {
                count -= direction;
                (direction, highest) = (1, y);
            }
        }

        return count;
    }

    /// <summary>Returns the shortest distance from a point to a curve.</summary>
    private static float GetDistance(ReducedCurve curve, SKPoint point)
    {
        return curve.Parts.SelectMany(part => part.Zip(part.Skip(1), GetLineDistance)).Min();

        float GetLineDistance(SKPoint first, SKPoint second)
        {
            var line = second - first;
            var position = (((point.X - first.X) * line.X) + ((point.Y - first.Y) * line.Y)) / Math.Max(line.LengthSquared, float.Epsilon);
            position = Math.Clamp(position, 0, 1);

            return SKPoint.Distance(point, first + new SKPoint(line.X * position, line.Y * position));
        }
    }

    #endregion
}
