using Mc3000Recharged.App.Charts;
using ScottPlot;

namespace Mc3000Recharged.App.ChartTests;

public sealed class TimeViewTests
{
    #region Constants

    private const double Hour = 3600;

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(1, 0, 3)]
    [InlineData(3, 0, 3)]
    [InlineData(5, 2, 5)]
    public void Start_NothingZoomed_ShowsLatestReadingsOfTheRange(double latest, double start, double end)
    {
        var view = CreateView(latest, 3);

        view.Start.Should().Be(start * Hour);
        view.End.Should().Be(end * Hour);
        view.IsAutomatic.Should().BeTrue();
    }

    [Theory]
    [InlineData(5, 0, 5 * Hour)]
    [InlineData(0, 0, 30)]
    public void Start_NoLimit_ShowsEverything(double latest, double start, double end)
    {
        var view = CreateView(latest, null);

        view.Start.Should().Be(start);
        view.End.Should().Be(end);
    }

    [Fact]
    public void Zoom_In_KeepsTheTimeBelowTheMouse()
    {
        var view = CreateView(5, 3);

        view.Zoom(3 * Hour, 2);

        var position = ((3 * Hour) - view.Start) / view.Span;
        position.Should().BeApproximately(1 / 3d, 1e-9);
        view.Span.Should().BeApproximately(3 * Hour / 1.5625, 1e-6);
        view.IsAutomatic.Should().BeFalse();
    }

    [Theory]
    [InlineData(1000, 30)]
    [InlineData(-1000, 3 * Hour)]
    public void Zoom_VeryFar_StaysWithinLimits(double steps, double span)
    {
        var view = CreateView(5, 3);

        view.Zoom(4 * Hour, steps);

        view.Span.Should().Be(span);
        view.Start.Should().BeInRange(0, (5 * Hour) - span);
    }

    [Fact]
    public void MoveTo_BeyondTheReadings_StopsAtTheEdges()
    {
        var view = CreateView(5, 3);

        view.MoveTo(-Hour);
        var first = view.Start;
        view.MoveTo(10 * Hour);

        first.Should().Be(0);
        view.Start.Should().Be(2 * Hour);
        view.IsAutomatic.Should().BeTrue();
    }

    [Fact]
    public void Latest_NewReading_OnlyMovesTheViewAtItsEnd()
    {
        var atEnd = CreateView(5, 3);
        var before = CreateView(5, 3);
        before.MoveTo(Hour);

        atEnd.Latest += 60;
        before.Latest += 60;

        atEnd.End.Should().Be((5 * Hour) + 60);
        before.Start.Should().Be(Hour);
    }

    [Theory]
    [InlineData(4, 1, false)]
    [InlineData(4.8, 1, false)]
    [InlineData(4.9, 1, true)]
    [InlineData(5, 10, true)]
    public void Zoom_InWhileLive_StaysLiveOnlyCloseToTheLatestReading(double hours, double steps, bool isLive)
    {
        var view = CreateView(5, 3);

        view.Zoom(hours * Hour, steps);

        view.IsLive.Should().Be(isLive);
        (view.End >= 5 * Hour).Should().Be(isLive);
    }

    [Fact]
    public void Zoom_OutAgainAfterNewReadings_IsLiveAgain()
    {
        var view = CreateView(5, 3);
        view.Zoom(3 * Hour, 3);
        var wasLive = view.IsLive;
        view.Latest += 60;

        view.Zoom(3 * Hour, -3);

        wasLive.Should().BeFalse();
        view.IsAutomatic.Should().BeTrue();
        view.End.Should().Be(view.Latest);
    }

    [Theory]
    [InlineData(1, 3d)]
    [InlineData(5, 3d)]
    [InlineData(5, null)]
    public void IsLive_SwitchedOff_HoldsTheViewUntilSwitchedOn(double latest, double? range)
    {
        var view = CreateView(latest, range);
        var (start, end) = (view.Start, view.End);

        view.IsLive = false;
        view.Latest += 4 * Hour;
        var held = (view.Start, view.End);
        view.IsLive = true;

        held.Should().Be((start, end));
        view.End.Should().Be(view.Latest);
        view.IsAutomatic.Should().BeTrue();
    }

    [Theory]
    [InlineData(3d)]
    [InlineData(null)]
    public void IsLive_SwitchedOnAfterMoving_KeepsTheZoom(double? range)
    {
        var view = CreateView(5, range);
        view.Zoom(4 * Hour, 4);
        var span = view.Span;
        view.MoveTo(Hour);
        view.Latest += Hour;

        view.IsLive = true;

        view.Span.Should().Be(span);
        view.End.Should().Be(6 * Hour);
        view.IsAutomatic.Should().BeFalse();
    }

    [Fact]
    public void MoveTo_BackAndForth_LeavesTheLiveViewAndReturnsToIt()
    {
        var view = CreateView(5, 3);

        view.MoveTo(Hour);
        var afterBack = view.IsLive;
        view.MoveTo(2 * Hour);

        afterBack.Should().BeFalse();
        view.IsLive.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MoveTo_EverythingAlreadyVisible_ChangesNothing(bool isLive)
    {
        var view = CreateView(1, 3);
        view.IsLive = isLive;

        view.MoveTo(-Hour);
        view.MoveTo(Hour);

        view.IsLive.Should().Be(isLive);
        view.Start.Should().Be(0);
    }

    [Fact]
    public void MoveTo_EverythingWasHeld_KeepsTheVisibleTime()
    {
        var view = CreateView(2, null);
        view.IsLive = false;
        view.Latest += Hour;

        view.MoveTo(0.5 * Hour);
        var span = view.Span;
        view.MoveTo(2 * Hour);

        span.Should().Be(2 * Hour);
        view.Span.Should().Be(2 * Hour);
        view.IsLive.Should().BeTrue();
        view.End.Should().Be(3 * Hour);
    }

    [Theory]
    [InlineData(3d)]
    [InlineData(null)]
    public void Zoom_WhileSwitchedOff_StaysOff(double? range)
    {
        var view = CreateView(5, range);
        view.IsLive = false;

        view.Zoom(5 * Hour, 2);
        view.Zoom(5 * Hour, -10);
        var end = view.End;
        view.Latest += Hour;

        view.IsLive.Should().BeFalse();
        view.End.Should().Be(end).And.Be(5 * Hour);
    }

    [Theory]
    [InlineData(1d, 1, 2)]
    [InlineData(6d, 0, 6)]
    [InlineData(null, 0, 2)]
    public void Range_ChangedWhileHeld_KeepsTheEnd(double? range, double start, double end)
    {
        var view = CreateView(8, 1);
        view.MoveTo(Hour);

        view.Range = range is { } hours ? TimeSpan.FromHours(hours) : null;
        view.Latest += Hour;

        view.IsLive.Should().BeFalse();
        view.Start.Should().Be(start * Hour);
        view.End.Should().Be(end * Hour);
    }

    [Theory]
    [InlineData(0, 10800, 1200, 13, "0:00", "3:00")]
    [InlineData(3590, 3650, 1000, 13, "0:59:50", "1:00:50")]
    [InlineData(0, 86400, 700, 9, "0:00", "24:00")]
    [InlineData(100, 7300, 500, 4, "0:30", "2:00")]
    [InlineData(0, 10368000, 1000, 9, "0:00", "2688:00")]
    public void Regenerate_TimeTicks_HaveRoundTimes(double start, double end, float width, int count, string first, string last)
    {
        using var paint = Paint.NewDisposablePaint();
        var ticks = new TimeTicks();

        ticks.Regenerate(new CoordinateRange(start, end), Edge.Bottom, new PixelLength(width), paint, new LabelStyle());

        ticks.Ticks.Should().HaveCount(count);
        ticks.Ticks[0].Label.Should().Be(first);
        ticks.Ticks[^1].Label.Should().Be(last);
    }

    #endregion

    #region Private Methods

    private static TimeView CreateView(double latestHours, double? rangeHours)
    {
        return new TimeView
        {
            Latest = latestHours * Hour,
            Range = rangeHours is { } hours ? TimeSpan.FromHours(hours) : null,
        };
    }

    #endregion
}
