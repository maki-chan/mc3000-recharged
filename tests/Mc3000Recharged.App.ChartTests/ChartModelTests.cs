using System.Globalization;
using Avalonia;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.Core.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>Tests how the chart moves between two readings.</summary>
public sealed class ChartModelTests
{
    #region Constants

    private const double Step = 0.25;

    #endregion

    #region Fields

    /// <summary>The curves have 1000 pixels then, because there are two axes on each side.</summary>
    private static readonly Size Size = new(1000 + (4 * ChartGeometry.AxisWidth), 568);

    private static readonly ChartColors Colors = new(
        SKColors.Black, SKColors.Gray, SKColors.Silver, SKColors.White, QuantityExtensions.Each.ToDictionary(quantity => quantity, _ => SKColors.Blue), []);

    private readonly TestClock _clock = new();
    private readonly SlotHistory _history = new(new TimeOrigin());
    private readonly ChartModel _model;
    private double _second;

    #endregion

    #region Constructors

    public ChartModelTests()
    {
        _model = new ChartModel(ChartData.Texts, _clock) { Range = TimeSpan.FromHours(1), IsAnimated = true };
        _model.Show([new ChartSlot(0, _history)], keepsView: false);
    }

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0.4, 1)]
    [InlineData(0.2, 1)]
    [InlineData(0.4, 60)]
    public void CreateFrame_ReadingsArriveRegularly_MovesEvenlyAndIsHardlyBehind(double interval, double speed)
    {
        const int frames = 10;
        Read(200, interval, speed);
        var heads = new List<double>();
        var delays = new List<double>();

        for (var reading = 0; reading < 5; reading++)
        {
            Add(interval * speed, 1400);

            for (var frame = 0; frame < frames; frame++)
            {
                _clock.Advance(interval / frames);
                heads.Add(CreateFrame().Slots[0].Head);
                delays.Add((_history.Latest - heads[^1]) / speed);
            }
        }

        var steps = heads.Zip(heads.Skip(1), (first, second) => second - first).ToArray();
        steps.Should().OnlyContain(step => Math.Abs(step - (interval * speed / frames)) < 0.02 * interval * speed / frames);
        delays.Should().OnlyContain(delay => delay >= 0 && delay <= interval * 1.1);
    }

    [Fact]
    public void CreateFrame_ReadingIsMissing_StopsAtTheLatestReading()
    {
        Read(20, 1, 1);

        _clock.Advance(5);
        var frame = CreateFrame();

        frame.Slots[0].Head.Should().Be(_history.Latest);
        _model.GetDelay(frame, Step).Should().BeNull();
    }

    [Theory]
    [InlineData(1401)]
    [InlineData(1500)]
    public void Reduce_NewReading_NeverJumps(int voltage)
    {
        // Long enough for a wide stair, whose end depends on the next reading.
        Read(60, 1, 1);
        _model.Zoom(_history.Latest, 100);
        _clock.Advance(5);
        var heights = new List<float> { GetEnd() };
        Add(1, voltage);
        var before = CreateFrame().Reduce(_model.Slots[0], Quantity.Voltage);

        for (var frame = 0; frame < 110; frame++)
        {
            heights.Add(GetEnd());
            _clock.Advance(0.01);
        }

        heights.Add(GetEnd());
        var total = Math.Abs(heights[^1] - heights[0]);
        total.Should().BeGreaterThan(1);
        heights.Zip(heights.Skip(1), (first, second) => Math.Abs(second - first)).Max().Should().BeLessThan(total / 15);
        before.Parts[^1].Should().OnlyContain(point => Math.Abs(point.Y - heights[0]) < 0.01);
    }

    [Theory]
    [InlineData(1400)]
    [InlineData(1401)]
    [InlineData(1900)]
    public void Reduce_FirstReadingsWithinOnePixel_AlwaysHasAnEnd(int voltage)
    {
        // The second reading can arrive right after the first one. If nothing changes, the third one only makes the line longer.
        Add(0, 1400);
        Add(0.01, 1400);
        var ends = new List<SKPoint?>();

        for (var reading = 0; reading < 3; reading++)
        {
            _clock.Advance(1);
            Add(1, voltage);

            for (var frame = 0; frame < 10; frame++)
            {
                ends.Add(CreateFrame().Reduce(_model.Slots[0], Quantity.Voltage).End);
                _clock.Advance(0.1);
            }
        }

        ends.Should().NotContainNulls();
    }

    [Fact]
    public void Reduce_NoisyValuesWithinOnePixel_KeepsTheEndSteady()
    {
        // About 1.4 seconds are one pixel, and 1 mV is about 8 pixels.
        for (var index = 0; index < 5000; index++)
        {
            _second += 0.2;
            ChartData.Add(_history, _second, 1400 + (index % 2));
        }

        var heights = new List<float>();

        for (var index = 0; index < 50; index++)
        {
            Add(0.2, 1400 + (index % 2));
            _clock.Advance(1);
            heights.Add(GetEnd());
        }

        (heights.Max() - heights.Min()).Should().BeLessThan(2);
    }

    [Fact]
    public void Reduce_LargeStepAtTheEnd_ShowsTheNewValue()
    {
        Read(200, 1, 1);

        Add(1, 1900);
        _clock.Advance(5);
        var frame = CreateFrame();

        GetEnd().Should().BeApproximately(frame.GetArea(_model.Slots[0], Quantity.Voltage).GetY(1.9f), 0.1f);
    }

    [Fact]
    public void CreateFrame_AfterGap_ShowsNewReadingAtOnce()
    {
        Read(20, 1, 1);
        _history.Interrupt();

        Add(30, 1500);
        var frame = CreateFrame();

        frame.Slots[0].Head.Should().Be(_history.Latest);
        frame.Reduce(_model.Slots[0], Quantity.Voltage).Parts.Should().HaveCount(2);
    }

    [Fact]
    public void CreateFrame_NotAnimated_ShowsEveryReadingAtOnce()
    {
        _model.IsAnimated = false;
        Read(20, 1, 1);

        Add(1, 4200);
        var frame = CreateFrame();

        frame.Slots[0].Head.Should().Be(_history.Latest);
        frame.Slots[0].Blend.Should().Be(1);
        frame.Ranges[Quantity.Voltage].Highest.Should().BeGreaterThan(4);
        _model.GetDelay(frame, Step).Should().BeNull();
    }

    [Fact]
    public void CreateFrame_ValueOutsideOfAxis_ChangesRangeSmoothly()
    {
        Read(20, 1, 1);
        _clock.Advance(5);
        var before = CreateFrame().Ranges[Quantity.Voltage];

        Add(1, 2000);
        var first = CreateFrame();
        var delay = _model.GetDelay(first, Step);
        _clock.Advance(RangeMotion.Duration.TotalSeconds / 4);
        var middle = CreateFrame().Ranges[Quantity.Voltage];
        _clock.Advance(1);
        var after = CreateFrame().Ranges[Quantity.Voltage];

        first.Ranges[Quantity.Voltage].Highest.Should().Be(before.Highest);
        delay.Should().Be(TimeSpan.Zero);
        middle.Highest.Should().BeInRange(before.Highest + 0.01, after.Highest - 0.01);
        after.Highest.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void Drag_Axis_FollowsTheMouseAtOnceAndStopsTheCurves()
    {
        Read(20, 1, 1);
        var before = CreateFrame();

        _model.BeginDrag(Quantity.Capacity, 1);
        _model.Drag(Quantity.Capacity, 0.5);
        Add(1, 1400);
        _clock.Advance(1);
        Add(1, 1400);
        _clock.Advance(1);
        var dragged = CreateFrame();
        _model.EndDrag(Quantity.Capacity);
        var released = CreateFrame();
        _clock.Advance(5);

        dragged.Ranges[Quantity.Capacity].Highest.Should().BeApproximately(before.Ranges[Quantity.Capacity].Highest * 2, 1e-6);
        dragged.Slots[0].Head.Should().Be(before.Slots[0].Head);
        released.Slots[0].Head.Should().Be(before.Slots[0].Head);
        CreateFrame().Slots[0].Head.Should().Be(_history.Latest);
    }

    [Fact]
    public void Move_CurvesGrow_KeepsThePositionOfTheMouse()
    {
        Read(200, 1, 60);
        var before = CreateFrame();

        _model.BeginMove();
        Add(60, 1400);
        _clock.Advance(1);
        _model.Move(0.1);
        var moved = CreateFrame();
        _model.EndMove();

        moved.Start.Should().BeApproximately(before.Start - 360, 1e-6);
        CreateFrame().Start.Should().Be(moved.Start);
    }

    [Theory]
    [InlineData(12, 0, 0)]
    [InlineData(1, 0.5, 1.2)]
    [InlineData(0.01, 0, 0.03)]
    public void GetDelay_Range_DependsOnTheVisibleMovement(double hours, double minimum, double maximum)
    {
        _model.Range = TimeSpan.FromHours(hours);
        Read(200, 1, 1);
        _clock.Advance(5);
        CreateFrame();
        Add(1, 1400);

        var delay = _model.GetDelay(CreateFrame(), Step);

        // Within 12 hours, one second is much less than a visible movement.
        (delay is null).Should().Be(hours > 1 || (hours.Equals(1) && 1000 / 3600d < Step));
        (delay?.TotalSeconds ?? 0).Should().BeInRange(minimum, maximum);
    }

    [Fact]
    public void GetDelay_OlderReadingsVisible_NeedsNoFrames()
    {
        Read(200, 1, 60);
        _model.Zoom(0, 5);
        _clock.Advance(5);
        CreateFrame();

        Add(60, 1400);
        var delay = _model.GetDelay(CreateFrame(), Step);

        delay.Should().BeNull();
    }

    [Fact]
    public void CreateFrame_UnitChangedAtCharger_OnlyChangesTheAxis()
    {
        Read(20, 1, 1);
        _model.BeginDrag(Quantity.Temperature, 1);
        _model.Drag(Quantity.Temperature, 0.5);
        _model.EndDrag(Quantity.Temperature);
        var celsius = CreateFrame();

        AddWithUnit(TemperatureUnit.Fahrenheit);
        var fahrenheit = CreateFrame();
        var areMoving = _model.GetDelay(fahrenheit, Step) == TimeSpan.Zero;
        AddWithUnit(TemperatureUnit.Celsius);
        var again = CreateFrame();

        // The readings are 27.5 °C, which are 81.5 °F.
        celsius.Ranges[Quantity.Temperature].Highest.Should().BeApproximately(120, 1e-6);
        fahrenheit.TemperatureUnit.Should().Be(TemperatureUnit.Fahrenheit);
        fahrenheit.Ranges[Quantity.Temperature].Should().Be(new AxisRange(0, 120, 20));
        fahrenheit.LooksLike(celsius, Step).Should().BeFalse();
        fahrenheit.Reduce(_model.Slots[0], Quantity.Temperature).End.GetValueOrDefault().Y
            .Should().BeApproximately((float)(fahrenheit.Plot.Bottom - (fahrenheit.Plot.Height * 81.5 / 120)), 0.01f);
        areMoving.Should().BeFalse();
        _model.IsAutomatic.Should().BeTrue();
        again.Ranges[Quantity.Temperature].Should().Be(new AxisRange(0, 60, 10));
    }

    [Fact]
    public void History_SlotWithOtherUnit_ShowsItsUnitAtOnce()
    {
        Read(20, 1, 1);
        CreateFrame();
        var other = new SlotHistory(new TimeOrigin());
        other.Add(DateTimeOffset.UnixEpoch, ChartData.CreateData(1400) with { TemperatureUnit = TemperatureUnit.Fahrenheit }, VoltageState.Live);

        _model.Show([new ChartSlot(1, other)], keepsView: false);

        CreateFrame().TemperatureUnit.Should().Be(TemperatureUnit.Fahrenheit);
        CreateFrame().Ranges[Quantity.Temperature].Should().Be(new AxisRange(0, 120, 20));
    }

    [Theory]
    [InlineData(27.5f, 27.5f, nameof(TemperatureUnit.Celsius), "27.5 °C")]
    [InlineData(27.5f, 27.5f, nameof(TemperatureUnit.Fahrenheit), "81.5 °F")]
    [InlineData(23.2f, 23.2f, nameof(TemperatureUnit.Fahrenheit), "73.7 °F")]
    [InlineData(-4.6f, -4.6f, nameof(TemperatureUnit.Fahrenheit), "23.8 °F")]
    [InlineData(-4.6f, 27.5f, nameof(TemperatureUnit.Fahrenheit), "23.8–81.5 °F")]
    [InlineData(float.NaN, float.NaN, nameof(TemperatureUnit.Fahrenheit), "– °F")]
    public void FormatRange_Temperature_LooksLikeOnTheCharger(float lowest, float highest, string unit, string expected)
    {
        var block = ValueBlock.Merge(ValueBlock.FromValue(lowest), ValueBlock.FromValue(highest));

        var text = Quantity.Temperature.FormatRange(block, CultureInfo.InvariantCulture, Enum.Parse<TemperatureUnit>(unit));

        text.Should().Be(expected);
    }

    [Fact]
    public void CreateFrame_SeveralSlots_HaveTheSameAxes()
    {
        var other = AddSlot(4100, 100);
        Read(50, 1, 1);

        var frame = CreateFrame();

        frame.Slots.Select(state => state.Slot.Index).Should().Equal(0, 3);
        frame.End.Should().BeGreaterThanOrEqualTo(100);
        frame.Ranges[Quantity.Voltage].Lowest.Should().BeLessThanOrEqualTo(1.4);
        frame.Ranges[Quantity.Voltage].Highest.Should().BeGreaterThanOrEqualTo(4.1);
        frame.Reduce(_model.Slots[0], Quantity.Voltage).End?.X.Should().BeApproximately(frame.GetArea(_model.Slots[0], Quantity.Voltage).GetX(frame.Slots[0].Head), 0.01f);
        frame.Reduce(other, Quantity.Voltage).End?.X.Should().BeApproximately(frame.GetArea(_model.Slots[0], Quantity.Voltage).GetX(100), 0.01f);
    }

    [Fact]
    public void Show_OtherSlots_KeepsTheViewOnlyIfRequested()
    {
        Read(100, 1, 1);
        CreateFrame();
        _model.Zoom(50, 3);
        var before = CreateFrame();

        AddSlot(4100, 100);
        var after = CreateFrame();
        var isAutomatic = _model.IsAutomatic;
        _model.Show([_model.Slots[1]], keepsView: false);

        (after.Start, after.End).Should().Be((before.Start, before.End));
        isAutomatic.Should().BeFalse();
        _model.IsAutomatic.Should().BeTrue();
    }

    [Fact]
    public void Show_SlotIsHidden_ItsReadingsDoNotMatter()
    {
        var changes = 0;
        Read(10, 1, 1);
        AddSlot(4100, 10);
        _model.Show([_model.Slots[1]], keepsView: true);
        _model.Changed += (_, _) => changes++;

        Add(1000, 1400);

        changes.Should().Be(0);
        CreateFrame().Slots.Single().Head.Should().Be(10);
    }

    [Fact]
    public void Read_SeveralSlots_ReturnsAllValuesAtThisTime()
    {
        AddSlot(4100, 100);
        _model.Show([.. _model.Slots, new ChartSlot(1, new SlotHistory(new TimeOrigin()))], keepsView: true);
        Read(51, 1, 1);
        _clock.Advance(10);
        var frame = CreateFrame();

        var readout = _model.Read(frame, new Point(frame.GetArea(_model.Slots[0], Quantity.Voltage).GetX(80), frame.Plot.Center.Y));

        // The first slot has no readings any more, and the last one never had any.
        readout?.Slots.Select(slot => slot.Slot.Index).Should().Equal(0, 3);
        readout?.Slots[0].Values[0].Value.IsEmpty.Should().BeTrue();
        readout?.Slots[1].Values[0].Value.Mean.Should().BeApproximately(4.1f, 0.001f);
    }

    [Fact]
    public void Highlight_WithoutCurve_IsIgnored()
    {
        AddSlot(4100, 100);
        Read(10, 1, 1);

        _model.Highlight = new ChartHighlight(2, null);
        var hidden = CreateFrame();
        _model.Highlight = new ChartHighlight(3, null);
        var visible = CreateFrame();

        hidden.Highlight.Should().BeNull();
        visible.Highlight.Should().Be(new ChartHighlight(3, null));
        visible.LooksLike(hidden, Step).Should().BeFalse();
    }

    [Theory]
    [InlineData(nameof(ChartLayout.Mixed), true, 3, true)]
    [InlineData(nameof(ChartLayout.BySlot), true, null, true)]
    [InlineData(nameof(ChartLayout.BySlot), false, 3, true)]
    [InlineData(nameof(ChartLayout.ByQuantity), true, 3, false)]
    public void FindHighlight_NearACurve_DependsOnTheLayout(string layout, bool hasAllQuantities, int? slot, bool isOneQuantity)
    {
        const int distance = 4;
        var added = AddSlot(4100, 100);
        Read(100, 1, 1);
        _model.Range = null;
        (_model.Quantities, _model.Layout) = (hasAllQuantities ? Quantity.All : Quantity.Voltage, Enum.Parse<ChartLayout>(layout));
        var frame = CreateFrame();
        var x = (float)frame.Plot.Center.X;
        var y = frame.Reduce(added, Quantity.Voltage).FindY(x).GetValueOrDefault();

        var near = frame.FindHighlight(new Point(x, y + distance));

        near.Should().Be(new ChartHighlight(slot, isOneQuantity ? Quantity.Voltage : null));
        frame.FindHighlight(new Point(frame.Plot.Left - 1, y)).Should().BeNull();
    }

    [Fact]
    public void FindHighlight_OnlySlotByQuantity_IsOneCurve()
    {
        Read(100, 1, 1);
        _model.Range = null;
        _model.Layout = ChartLayout.ByQuantity;
        var frame = CreateFrame();
        var x = (float)frame.Plot.Center.X;
        var y = frame.Reduce(_model.Slots[0], Quantity.Capacity).FindY(x).GetValueOrDefault();

        frame.FindHighlight(new Point(x, y)).Should().Be(new ChartHighlight(_model.Slots[0].Index, Quantity.Capacity));
    }

    [Fact]
    public void FindHighlight_FarFromAllCurves_ReturnsNull()
    {
        Read(100, 1, 1);
        _model.Range = null;
        _model.Quantities = Quantity.Capacity;
        var frame = CreateFrame();
        var x = (float)frame.Plot.Center.X;
        var y = frame.Reduce(_model.Slots[0], Quantity.Capacity).FindY(x).GetValueOrDefault();

        frame.FindHighlight(new Point(x, y + 10)).Should().BeNull();
        frame.FindHighlight(new Point(x, y - 10)).Should().BeNull();
    }

    [Theory]
    [InlineData(500, 8.5f, 9.5f)]
    [InlineData(34, 8, 9)]
    public void FindHighlight_AnyFieldHeight_LeavesRoomWithoutAnyCurve(int height, float near, float far)
    {
        Read(100, 1, 1);
        (_model.Range, _model.Quantities) = (null, Quantity.Capacity);
        var margin = Size.Height - CreateFrame().Plot.Height;
        var frame = _model.CreateFrame(Size.WithHeight(height + margin), Colors);
        var x = (float)frame.Plot.Center.X;
        var y = frame.Reduce(_model.Slots[0], Quantity.Capacity).FindY(x).GetValueOrDefault();

        // Towards the middle, so that the point is inside of the field.
        var direction = y > frame.Plot.Center.Y ? -1 : 1;

        frame.Plot.Height.Should().Be(height);
        frame.FindHighlight(new Point(x, y + (direction * near))).Should().NotBeNull();
        frame.FindHighlight(new Point(x, y + (direction * far))).Should().BeNull();
    }

    [Theory]
    [InlineData(5.5f, true)]
    [InlineData(8, false)]
    public void FindHighlight_BetweenTwoCurves_PrefersTheHighlightedOne(float position, bool isKept)
    {
        const float distance = 10;
        var other = AddSlot(1405, 100);
        Read(100, 1, 1);
        (_model.Range, _model.Quantities) = (null, Quantity.Voltage);
        var first = _model.Slots[0];
        var (upper, lower) = FindHeights(CreateFrame());

        // Zooms the axis until the curves have the right distance.
        _model.BeginDrag(Quantity.Voltage, 0);
        _model.Highlight = new ChartHighlight(first.Index, Quantity.Voltage);
        var frame = CreateFrame();

        for (var drag = 0d; lower - upper < distance && drag > -50; drag -= 0.01)
        {
            _model.Drag(Quantity.Voltage, drag);
            frame = CreateFrame();
            (upper, lower) = FindHeights(frame);
        }

        var share = position / distance;
        var highlight = frame.FindHighlight(new Point(frame.Plot.Center.X, float.Lerp(lower, upper, share)));

        highlight?.Slot.Should().Be(isKept ? first.Index : other.Index);

        (float Upper, float Lower) FindHeights(ChartFrame current)
        {
            var x = (float)current.Plot.Center.X;

            return (current.Reduce(other, Quantity.Voltage).FindY(x).GetValueOrDefault(), current.Reduce(first, Quantity.Voltage).FindY(x).GetValueOrDefault());
        }
    }

    [Fact]
    public void GetDistance_SteepLine_IsNotOnlyMeasuredVertically()
    {
        const float maximum = 6;
        var curve = new ReducedCurve([[new SKPoint(0, 0), new SKPoint(50, 0), new SKPoint(50, 100)], [new SKPoint(80, 100)]]);

        curve.GetDistance(new SKPoint(54, 50), maximum).Should().BeApproximately(4, 0.001f);
        curve.GetDistance(new SKPoint(20, 3), maximum).Should().BeApproximately(3, 0.001f);
        curve.GetDistance(new SKPoint(83, 104), maximum).Should().BeApproximately(5, 0.001f);
        curve.GetDistance(new SKPoint(65, 100), maximum).Should().Be(float.PositiveInfinity);
        curve.GetDistance(new SKPoint(20, 7), maximum).Should().Be(float.PositiveInfinity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(3)]
    public Task Render_Highlight_StandsOut(int? highlighted)
    {
        // The fonts are part of the app.
        return TestApp.RunAsync(() =>
        {
            var model = new ChartModel(ChartData.Texts, _clock) { IsForSeveralSlots = true, Quantities = Quantity.Voltage };
            var first = ChartData.CreateHistory(Enumerable.Repeat(1400, 100));
            var second = ChartData.CreateHistory(Enumerable.Repeat(4100, 100));
            SKColor[] slots = [SKColors.Red, SKColors.Lime, SKColors.Yellow, SKColors.Blue];
            model.Show([new ChartSlot(0, first), new ChartSlot(3, second)], keepsView: false);
            model.Highlight = highlighted is null ? null : new ChartHighlight(highlighted, null);

            using var surface = SKSurface.Create(new SKImageInfo((int)Size.Width, (int)Size.Height));
            new ChartPlot().Render(surface.Canvas, model.CreateFrame(Size, Colors with { Slots = slots }));
            using var image = surface.Snapshot();
            using var bitmap = SKBitmap.FromImage(image);
            var pixels = bitmap.Pixels.ToHashSet();

            pixels.Contains(slots[0]).Should().Be(highlighted != 3);
            pixels.Contains(slots[3]).Should().Be(highlighted != 0);

            return Task.CompletedTask;
        });
    }

    #endregion

    #region Private Methods

    /// <summary>Shows another slot with a constant voltage and one reading per second.</summary>
    private ChartSlot AddSlot(int voltage, int seconds)
    {
        var slot = new ChartSlot(3, ChartData.CreateHistory(Enumerable.Repeat(voltage, seconds + 1)));
        _model.Show([.. _model.Slots, slot], keepsView: true);

        return slot;
    }

    private void AddWithUnit(TemperatureUnit unit)
    {
        _second++;
        _history.Add(DateTimeOffset.UnixEpoch.AddSeconds(_second), ChartData.CreateData(1400) with { TemperatureUnit = unit }, VoltageState.Live);
        _clock.Advance(1);
    }

    /// <summary>Adds readings at regular times.</summary>
    /// <param name="count">The number of readings.</param>
    /// <param name="interval">The time between them in seconds.</param>
    /// <param name="speed">How much faster than the clock the charger is.</param>
    private void Read(int count, double interval, double speed)
    {
        for (var index = 0; index < count; index++)
        {
            Add(interval * speed, 1400);
            CreateFrame();
            _clock.Advance(interval);
        }
    }

    private void Add(double seconds, int voltage)
    {
        _second += seconds;
        ChartData.Add(_history, _second, voltage);
    }

    private ChartFrame CreateFrame() => _model.CreateFrame(Size, Colors);

    private float GetEnd() => CreateFrame().Reduce(_model.Slots[0], Quantity.Voltage).End.GetValueOrDefault().Y;

    #endregion
}
