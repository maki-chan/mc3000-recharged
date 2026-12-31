using Avalonia;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.TestSupport;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>Tests the drawing of curves that go up and down so often that normal lines would be too slow.</summary>
public sealed class ChartCurvesTests
{
    #region Constants

    private const int Width = 1096;

    #endregion

    #region Fields

    private static readonly ChartColors Colors = new(
        SKColors.Black,
        SKColors.Gray,
        SKColors.White,
        SKColors.White,
        QuantityExtensions.Each.ToDictionary(quantity => quantity, _ => SKColors.Blue),
        [SKColors.Red, SKColors.Blue]);

    private readonly ChartModel _model = new(ChartData.Texts, new TestClock()) { IsForSeveralSlots = true, Range = null };

    #endregion

    #region Constructors

    public ChartCurvesTests()
    {
        // 400 peaks for each slot.
        _model.Show(
            [.. Enumerable.Range(0, 2).Select(slot => new ChartSlot(slot, ChartData.CreateHistory(Enumerable.Range(0, 8000).Select(GetVoltage))))],
            keepsView: false);

        static int GetVoltage(int second) => second % 20 < 10 ? 1000 : 4000;
    }

    #endregion

    #region Public Methods

    [Fact]
    public Task Render_DenseCurves_DrawsAllSlots()
    {
        return TestApp.RunAsync(() =>
        {
            var plot = new ChartPlot();
            var frame = CreateFrame(500);

            using var bitmap = Draw(plot, frame);

            frame.Reduce(_model.Slots[0], Quantity.Voltage).Length.Should().BeGreaterThan(40_000);
            CountCurvePixels(bitmap, frame).Should().BeGreaterThan(100_000);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Render_HeightChanges_StretchesTheCurvesUntilItIsFinished()
    {
        return TestApp.RunAsync(() =>
        {
            var plot = new ChartPlot();
            using var first = Draw(plot, CreateFrame(500));
            var moving = CreateFrame(550) with { IsResizing = true };
            var final = CreateFrame(550);

            using var stretched = Draw(plot, moving);
            using var exact = Draw(plot, final);

            var expected = CountCurvePixels(exact, final);
            CountCurvePixels(stretched, moving).Should().BeCloseTo(expected, (uint)expected / 20);

            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Render_CurveMoves_LooksTheSame(bool isDense)
    {
        return TestApp.RunAsync(() =>
        {
            // The dashed current has steep steps. Some of them leave the picture at the left edge.
            const int distance = 200;
            const int step = 5;
            var history = new SlotHistory(new TimeOrigin());

            for (var second = 0; second < 4000; second++)
            {
                var data = ChartData.CreateData(2500) with { CurrentMa = second % (isDense ? 20 : 300) < 10 ? 2000 : 100 };
                history.Add(DateTimeOffset.UnixEpoch.AddSeconds(second), data, VoltageState.Live);
            }

            var model = new ChartModel(ChartData.Texts, new TestClock()) { Range = null, Quantities = Quantity.Current };
            model.Show([new ChartSlot(0, history)], keepsView: false);
            var plot = new ChartPlot();
            var size = new Size(Width, 500);
            model.CreateFrame(size, Colors);
            model.Zoom(2000, 3);
            var frame = model.CreateFrame(size, Colors);
            var width = frame.Plot.Width;
            using var first = Draw(plot, frame);
            model.BeginMove();
            var worst = 0;

            for (var pixel = step; pixel <= distance; pixel += step)
            {
                model.Move(-pixel / width);
                using var moved = Draw(plot, model.CreateFrame(size, Colors));
                worst = Math.Max(worst, CountDifferences(first, moved, frame.Plot, pixel));
            }

            worst.Should().BeLessThan(CountCurvePixels(first, frame) / 50);

            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(Width, 550, true)]
    [InlineData(Width, 450, true)]
    [InlineData(Width, 900, false)]
    [InlineData(Width + 100, 500, false)]
    public void IsStretched_OtherSize_OnlyAcceptsASimilarHeight(int width, int height, bool expected)
    {
        var before = CreateFrame(500);

        var after = _model.CreateFrame(new Size(width, height), Colors);

        after.IsStretched(before, 1.35).Should().Be(expected);
    }

    [Fact]
    public void IsStretched_OtherTime_ReturnsFalse()
    {
        var before = CreateFrame(500);
        _model.Zoom(4000, 1);

        CreateFrame(500).IsStretched(before, 1.35).Should().BeFalse();
    }

    [Fact]
    public void ReduceAll_SeveralSlots_ReturnsTheSameCurves()
    {
        var (first, second) = (CreateFrame(500), CreateFrame(500));

        first.ReduceAll([.. _model.Slots.Select(slot => (slot, Quantity.Voltage))]);

        foreach (var slot in _model.Slots)
        {
            var expected = second.Reduce(slot, Quantity.Voltage).Parts.Should().ContainSingle().Which;
            first.Reduce(slot, Quantity.Voltage).Parts.Should().ContainSingle().Which.Should().Equal(expected);
        }
    }

    #endregion

    #region Private Methods

    private static SKBitmap Draw(ChartPlot plot, ChartFrame frame)
    {
        var bitmap = new SKBitmap((int)frame.Size.Width, (int)frame.Size.Height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        plot.Render(canvas, frame);

        return bitmap;
    }

    private static int CountCurvePixels(SKBitmap bitmap, ChartFrame frame)
    {
        var count = 0;

        for (var y = (int)frame.Plot.Top; y < frame.Plot.Bottom; y++)
        {
            for (var x = (int)frame.Plot.Left; x < frame.Plot.Right; x++)
            {
                count += bitmap.GetPixel(x, y) == SKColors.White ? 0 : 1;
            }
        }

        return count;
    }

    /// <summary>Compares what is visible in both pictures.</summary>
    /// <param name="first">The first picture.</param>
    /// <param name="moved">The picture after the curve has moved to the left.</param>
    /// <param name="plot">The rectangle inside the axes.</param>
    /// <param name="distance">How many pixels it has moved.</param>
    private static int CountDifferences(SKBitmap first, SKBitmap moved, Rect plot, int distance)
    {
        const int tolerance = 80;
        var count = 0;

        for (var y = (int)plot.Top + 1; y < plot.Bottom - 1; y++)
        {
            for (var x = (int)plot.Left + distance + 1; x < plot.Right - 1; x++)
            {
                count += Math.Abs(first.GetPixel(x, y).Red - moved.GetPixel(x - distance, y).Red) > tolerance ? 1 : 0;
            }
        }

        return count;
    }

    private ChartFrame CreateFrame(int height) => _model.CreateFrame(new Size(Width, height), Colors);

    #endregion
}
