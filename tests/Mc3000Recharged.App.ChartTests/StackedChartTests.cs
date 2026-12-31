using Avalonia;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.Core.Protocol;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>Tests the chart with one field for each quantity or slot.</summary>
public sealed class StackedChartTests
{
    #region Constants

    private const int Width = 900;
    private const int Height = 500;

    #endregion

    #region Fields

    private static readonly SKColor[] SlotColors = [SKColors.Red, SKColors.Lime, SKColors.Yellow, SKColors.Blue];

    private static readonly ChartColors Colors = new(
        SKColors.Black,
        SKColors.Gray,
        SKColors.Silver,
        SKColors.White,
        QuantityExtensions.Each.Zip(SlotColors).ToDictionary(pair => pair.First, pair => pair.Second),
        SlotColors);

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(nameof(ChartLayout.BySlot), 1, ChartGeometry.SlotDistance)]
    [InlineData(nameof(ChartLayout.BySlot), 4, ChartGeometry.SlotDistance)]
    [InlineData(nameof(ChartLayout.ByQuantity), 1, ChartGeometry.QuantityDistance)]
    [InlineData(nameof(ChartLayout.ByQuantity), 4, ChartGeometry.QuantityDistance)]
    public void Fields_Stacked_FillTheHeightWithoutOverlap(string layout, int count, double distance)
    {
        var geometry = CreateGeometry(Enum.Parse<ChartLayout>(layout), count, count);

        var (plot, fields) = (geometry.Plot, geometry.Fields);

        fields.Should().HaveCount(count);
        fields[0].Top.Should().Be(plot.Top);
        fields[^1].Bottom.Should().BeApproximately(plot.Bottom, 1e-9);
        fields.Select(field => Math.Round(field.Height, 6)).Distinct().Should().ContainSingle();
        fields.Zip(fields.Skip(1), (first, second) => second.Top - first.Bottom).Should().OnlyContain(value => Math.Abs(value - distance) < 1e-9);
        fields.Should().OnlyContain(field => field.Left.Equals(plot.Left) && field.Right.Equals(plot.Right));
    }

    [Theory]
    [InlineData(nameof(ChartLayout.Mixed), 0, 0)]
    [InlineData(nameof(ChartLayout.BySlot), 1, 1)]
    [InlineData(nameof(ChartLayout.ByQuantity), 2, 2)]
    public void GetField_SlotAndQuantity_DependsOnTheLayout(string layout, int slotRow, int quantityRow)
    {
        const int secondSlot = 3;
        var geometry = new ChartGeometry(new Size(Width, Height), Enum.Parse<ChartLayout>(layout), QuantityExtensions.Each, [0, secondSlot, 2]);

        var bySlot = geometry.GetField(secondSlot, layout == nameof(ChartLayout.ByQuantity) ? Quantity.Capacity : Quantity.Voltage);
        var byQuantity = geometry.GetField(layout == nameof(ChartLayout.BySlot) ? secondSlot : 0, Quantity.Capacity);

        bySlot.Should().Be(geometry.Fields[slotRow]);
        byQuantity.Should().Be(geometry.Fields[quantityRow]);
    }

    [Fact]
    public void GetField_BySlotWithoutValues_IsTheOnlyField()
    {
        var geometry = CreateGeometry(ChartLayout.BySlot, 4, slotCount: 0);

        geometry.GetField(2, Quantity.Voltage).Should().Be(geometry.Plot);
    }

    [Fact]
    public void FindAxis_ByQuantity_ReturnsTheQuantityOfTheField()
    {
        Quantity[] visible = [Quantity.Voltage, Quantity.Capacity, Quantity.Temperature];
        var geometry = new ChartGeometry(new Size(Width, Height), ChartLayout.ByQuantity, visible, [0]);
        var (plot, capacity) = (geometry.Plot, geometry.Fields[1]);
        var x = plot.Left - 10;

        geometry.Fields.Select(field => geometry.FindAxis(new Point(x, field.Center.Y))?.Quantity).Should().Equal([.. visible]);
        geometry.FindAxis(new Point(x, capacity.Top - 1)).Should().Be(new ChartAxis(Quantity.Capacity, 1));
        geometry.FindAxis(new Point(x, capacity.Bottom + 1)).Should().Be(new ChartAxis(Quantity.Capacity, 1));
        geometry.FindAxis(new Point(plot.Center.X, capacity.Center.Y)).Should().BeNull();
        geometry.FindAxis(new Point(plot.Right + 10, capacity.Center.Y)).Should().BeNull();
        geometry.FindAxis(new Point(x, plot.Bottom + 1)).Should().BeNull();
    }

    [Fact]
    public void FindAxis_BySlot_ReturnsAllAxesOfEachField()
    {
        var geometry = CreateGeometry(ChartLayout.BySlot, 4, 3);
        var (plot, y) = (geometry.Plot, geometry.Fields[2].Center.Y);
        double[] positions = [plot.Left - 10, plot.Left - ChartGeometry.AxisWidth - 10, plot.Right + 10, plot.Right + ChartGeometry.AxisWidth + 10];

        var axes = positions.Select(x => geometry.FindAxis(new Point(x, y)));

        axes.Should().Equal(QuantityExtensions.Each.Select(quantity => (ChartAxis?)new ChartAxis(quantity, 2)));
        geometry.FindAxis(new Point(plot.Center.X, y)).Should().BeNull();
    }

    [Fact]
    public void FindAxis_NothingVisible_ReturnsNull()
    {
        var geometry = CreateGeometry(ChartLayout.ByQuantity, quantityCount: 0, slotCount: 1);

        geometry.FindAxis(new Point(1, Height / 2d)).Should().BeNull();
    }

    [Theory]
    [InlineData(nameof(ChartLayout.BySlot))]
    [InlineData(nameof(ChartLayout.ByQuantity))]
    public void IsDrawable_NoRoomForAllFields_IsFalse(string layout)
    {
        var model = CreateModel(Quantity.All, slotCount: 4, Enum.Parse<ChartLayout>(layout));

        model.CreateFrame(new Size(Width, 80), Colors).IsDrawable.Should().BeFalse();
        model.CreateFrame(new Size(Width, model.MinimumHeight), Colors).IsDrawable.Should().BeTrue();
    }

    [Fact]
    public void CreateFrame_OneField_HasAsManyStepsAsAMixedChart()
    {
        var model = CreateModel(Quantity.All, slotCount: 1);
        var several = CreateFrame(model).Ranges[Quantity.Current];

        model.Quantities = Quantity.Current;
        var one = CreateFrame(model).Ranges[Quantity.Current];

        (several.Span / several.Step).Should().BeApproximately(ValueScale.StackedStepCount, 1e-9);
        (one.Span / one.Step).Should().BeApproximately(ValueScale.DefaultStepCount, 1e-9);
    }

    [Fact]
    public void CreateFrame_BySlot_HasTheSameAxesButOnlyFieldsForSlotsWithValues()
    {
        var model = CreateModel(Quantity.All, slotCount: 2, ChartLayout.BySlot);
        var empty = new SlotHistory(new TimeOrigin());
        ChartData.Add(empty, 0, 0, VoltageState.NoBattery);
        model.Show([new ChartSlot(2, empty), .. model.Slots], keepsView: true);

        var frame = CreateFrame(model);

        var (first, second) = (frame.GetArea(model.Slots[1], Quantity.Voltage), frame.GetArea(model.Slots[2], Quantity.Voltage));
        frame.Fields.Should().HaveCount(2);
        frame.GetField(model.Slots[1], Quantity.Voltage).Should().Be(frame.Fields[0]);
        (second.GetY(3) - first.GetY(3)).Should().BeApproximately((float)(frame.Fields[1].Top - frame.Fields[0].Top), 0.01f);
    }

    [Fact]
    public void LooksLike_SlotGetsItsFirstReading_IsFalse()
    {
        var model = CreateModel(Quantity.Voltage, slotCount: 1, ChartLayout.BySlot);
        var empty = new SlotHistory(new TimeOrigin());
        model.Show([.. model.Slots, new ChartSlot(1, empty)], keepsView: true);
        var before = CreateFrame(model);

        ChartData.Add(empty, 0, 3000);
        var after = CreateFrame(model);

        before.Fields.Should().ContainSingle();
        after.Fields.Should().HaveCount(2);
        after.LooksLike(before, 1).Should().BeFalse();
    }

    [Fact]
    public void Layout_ChangesWhileAnimated_ShowsTheNewAxesAtOnce()
    {
        var model = CreateModel(Quantity.All, slotCount: 2);
        model.IsAnimated = true;
        model.Layout = ChartLayout.Mixed;
        var mixed = CreateFrame(model);

        model.Layout = ChartLayout.ByQuantity;
        var stacked = CreateFrame(model);

        stacked.LooksLike(mixed, 1).Should().BeFalse();
        stacked.Ranges[Quantity.Current].Should().NotBe(mixed.Ranges[Quantity.Current]);
        model.GetDelay(stacked, 1).Should().NotBe(TimeSpan.Zero);
    }

    [Fact]
    public void ReadEnd_LiveOrHeld_ReturnsTheLastVisibleValues()
    {
        var model = CreateModel(Quantity.Voltage, slotCount: 2);
        var empty = new SlotHistory(new TimeOrigin());
        ChartData.Add(empty, 0, 0, VoltageState.NoBattery);
        model.Show([.. model.Slots, new ChartSlot(2, empty)], keepsView: true);
        var live = model.ReadEnd(CreateFrame(model));

        model.Zoom(0, 5);
        model.IsLive = false;
        var frame = CreateFrame(model);
        var held = model.ReadEnd(frame);

        live.Select(slot => slot.Slot.Index).Should().Equal(0, 1);
        live.Select(GetVoltage).Should().Equal(2.999f, 3.999f);
        frame.End.Should().BeLessThan(900);
        held.Select(GetVoltage).Should().OnlyContain(value => Math.Abs((value % 1) - (frame.End / 1000)) < 0.002);
    }

    [Theory]
    [InlineData(nameof(ChartLayout.ByQuantity), false, false)]
    [InlineData(nameof(ChartLayout.ByQuantity), true, false)]
    [InlineData(nameof(ChartLayout.ByQuantity), true, true)]
    [InlineData(nameof(ChartLayout.BySlot), false, false)]
    [InlineData(nameof(ChartLayout.BySlot), true, false)]
    [InlineData(nameof(ChartLayout.BySlot), true, true)]
    public Task Render_AllQuantities_DrawsEachCurveOnlyInItsField(string layout, bool isDense, bool isResizing)
    {
        return TestApp.RunAsync(() =>
        {
            const int margin = 3;
            var isBySlot = layout == nameof(ChartLayout.BySlot);
            var model = CreateModel(Quantity.All, isBySlot ? 4 : 1, Enum.Parse<ChartLayout>(layout), isDense, isForSeveralSlots: isBySlot);
            var plot = new ChartPlot();
            using var before = Draw(plot, CreateFrame(model));
            var frame = isResizing
                ? model.CreateFrame(new Size(Width, Height + 60), Colors) with { IsResizing = true }
                : CreateFrame(model);

            using var bitmap = Draw(plot, frame);

            for (var index = 0; index < QuantityExtensions.Each.Count; index++)
            {
                // Each quantity has its own color, so it appears in the fields of all slots, but not between them.
                var fields = isBySlot ? frame.Fields : [frame.Fields[index]];
                var rows = FindRows(bitmap, SlotColors[index], frame.Plot);

                // The voltage is in front of the others, which can hide dense curves completely.
                var visible = isDense && isBySlot && index > 0 ? [] : fields;
                visible.Should().OnlyContain(field => rows.Any(row => row >= field.Top - margin && row <= field.Bottom + margin));
                rows.Should().OnlyContain(row => fields.Any(field => row >= (int)field.Top - margin && row <= field.Bottom + margin));
            }

            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(nameof(ChartLayout.Mixed), true, true)]
    [InlineData(nameof(ChartLayout.BySlot), true, false)]
    [InlineData(nameof(ChartLayout.ByQuantity), true, true)]
    [InlineData(nameof(ChartLayout.Mixed), false, false)]
    [InlineData(nameof(ChartLayout.ByQuantity), false, false)]
    public Task Render_AnyLayout_OnlyHasDashesIfTheColorsBelongToTheSlots(string layout, bool isForSeveralSlots, bool hasDashes)
    {
        return TestApp.RunAsync(() =>
        {
            var model = CreateModel(Quantity.Voltage, slotCount: 1, Enum.Parse<ChartLayout>(layout), isForSeveralSlots: isForSeveralSlots);
            var voltage = Measure(CreateFrame(model));

            model.Quantities = Quantity.Capacity;
            var capacity = Measure(CreateFrame(model));

            voltage.Should().BeGreaterThan(0.95);
            capacity.Should().BeInRange(hasDashes ? 0.2 : 0.95, hasDashes ? 0.8 : 1);

            return Task.CompletedTask;
        });

        // Returns the share of the columns that contain the color of the curve.
        static double Measure(ChartFrame frame)
        {
            using var bitmap = Draw(new ChartPlot(), frame);
            var start = (int)frame.Plot.Left + 5;
            var width = (int)frame.GetX(990) - start;
            var rows = Enumerable.Range((int)frame.Plot.Top, (int)frame.Plot.Height).ToArray();

            return Enumerable.Range(start, width).Count(x => rows.Any(y => SlotColors.Contains(bitmap.GetPixel(x, y)))) / (double)width;
        }
    }

    #endregion

    #region Private Methods

    private static float GetVoltage(SlotReadout slot) => slot.Values[0].Value.Highest;

    private static ChartGeometry CreateGeometry(ChartLayout layout, int quantityCount, int slotCount)
    {
        return new ChartGeometry(new Size(Width, Height), layout, QuantityExtensions.Each.Take(quantityCount), Enumerable.Range(0, slotCount));
    }

    /// <summary>Creates a chart with 1000 readings for each slot. Their voltages rise by 1 mV each second.</summary>
    private static ChartModel CreateModel(
        Quantity quantities, int slotCount, ChartLayout layout = ChartLayout.ByQuantity, bool isDense = false, bool isForSeveralSlots = true)
    {
        const int count = 1000;
        const int denseCount = 20_000;
        var model = new ChartModel(ChartData.Texts, new TestClock()) { Range = null, IsForSeveralSlots = isForSeveralSlots, Quantities = quantities, Layout = layout };
        var slots = Enumerable.Range(0, slotCount)
            .Select(index => new ChartSlot(index, isDense ? CreateDenseHistory(denseCount) : ChartData.CreateHistory(Enumerable.Range((index + 2) * count, count))))
            .ToArray();
        model.Show(slots, keepsView: false);

        return model;
    }

    /// <summary>All values go up and down so often that the curves are drawn as triangles.</summary>
    private static SlotHistory CreateDenseHistory(int count)
    {
        const int period = 20;
        var history = new SlotHistory(new TimeOrigin());
        var low = new LiveData { VoltageMv = 1000, CurrentMa = 100, CapacityMah = 100, BatteryTemperatureC = 10 };
        var high = new LiveData { VoltageMv = 4000, CurrentMa = 2000, CapacityMah = 2000, BatteryTemperatureC = 45 };

        for (var second = 0; second < count; second++)
        {
            history.Add(DateTimeOffset.UnixEpoch.AddSeconds(second), second % period < period / 2 ? low : high, VoltageState.Live);
        }

        return history;
    }

    private static ChartFrame CreateFrame(ChartModel model) => model.CreateFrame(new Size(Width, Height), Colors);

    private static SKBitmap Draw(ChartPlot plot, ChartFrame frame)
    {
        using var surface = SKSurface.Create(new SKImageInfo((int)frame.Size.Width, (int)frame.Size.Height));
        plot.Render(surface.Canvas, frame);
        using var image = surface.Snapshot();

        return SKBitmap.FromImage(image);
    }

    /// <summary>Returns the rows of the picture that contain a color, from top to bottom.</summary>
    private static int[] FindRows(SKBitmap bitmap, SKColor color, Rect plot)
    {
        return
        [
            .. Enumerable.Range(0, bitmap.Height)
                .Where(y => Enumerable.Range((int)plot.Left, (int)plot.Width).Any(x => bitmap.GetPixel(x, y) == color)),
        ];
    }

    #endregion
}
