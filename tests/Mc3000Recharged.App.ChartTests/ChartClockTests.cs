using System.Globalization;
using Mc3000Recharged.App.Charts;
using ScottPlot;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>In 2027, the clocks in Berlin are changed on March 28 and October 31.</summary>
public sealed class ChartClockTests
{
    #region Constants

    private const double Hour = 3600;

    #endregion

    #region Fields

    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>October 31, 0:00 in Berlin.</summary>
    private static readonly DateTimeOffset Autumn = new(2027, 10, 30, 22, 0, 0, TimeSpan.Zero);

    /// <summary>March 28, 0:00 in Berlin.</summary>
    private static readonly DateTimeOffset Spring = new(2027, 3, 27, 23, 0, 0, TimeSpan.Zero);

    #endregion

    #region Public Methods

    [Fact]
    public void Regenerate_ClocksChangedInAutumn_LabelsTheSameHourTwice()
    {
        var ticks = CreateTicks(Autumn, 0, 5 * Hour, 500);

        ticks.Select(tick => tick.Label).Should().Equal("31. Okt.", "01:00", "02:00", "02:00", "03:00", "04:00");
        ticks.Select(tick => tick.Position / Hour).Should().Equal(0, 1, 2, 3, 4, 5);
    }

    [Fact]
    public void Regenerate_ClocksChangedInSpring_LeavesOutTheMissingHour()
    {
        var ticks = CreateTicks(Spring, 0, 4 * Hour, 400);

        ticks.Select(tick => tick.Label).Should().Equal("28. März", "01:00", "03:00", "04:00", "05:00");
        ticks.Select(tick => tick.Position / Hour).Should().Equal(0, 1, 2, 3, 4);
    }

    [Theory]
    [InlineData(1.5, 3.5)]
    [InlineData(2.25, 2.75)]
    [InlineData(2.9, 3.1)]
    [InlineData(-30, 40)]
    public void Regenerate_ZoomedAroundTheChange_HasAscendingLabelsThatFit(double start, double end)
    {
        const double width = 700;

        var ticks = CreateTicks(Autumn, start * Hour, end * Hour, width);

        ticks.Should().HaveCountGreaterThan(2);
        ticks.Should().OnlyContain(tick => tick.Position >= start * Hour && tick.Position <= end * Hour);
        ticks.Zip(ticks.Skip(1), (first, second) => second.Position - first.Position)
            .Should().OnlyContain(distance => distance / (end - start) / Hour * width >= 60);
    }

    [Theory]
    [InlineData(1, "31. Okt., 01:00:00")]
    [InlineData(2.5, "31. Okt., 02:30:00")]
    [InlineData(3.5, "31. Okt., 02:30:00")]
    [InlineData(4, "31. Okt., 03:00:00")]
    [InlineData(25, "1. Nov., 00:00:00")]
    public void Format_ClocksChangedInAutumn_RepeatsTheHour(double hours, string expected)
    {
        new ChartClock(Autumn, Berlin).Format(hours * Hour, German).Should().Be(expected);
    }

    [Theory]
    [InlineData(1.5, "28. März, 01:30:00")]
    [InlineData(2, "28. März, 03:00:00")]
    public void Format_ClocksChangedInSpring_SkipsTheHour(double hours, string expected)
    {
        new ChartClock(Spring, Berlin).Format(hours * Hour, German).Should().Be(expected);
    }

    [Fact]
    public void Format_English_HasTheUsualOrder()
    {
        var text = new ChartClock(Autumn, Berlin).Format(14.25 * Hour, CultureInfo.GetCultureInfo("en-US"));

        // The space before PM is not the usual one in every version.
        text.Replace('\u202F', ' ').Should().Be("Oct 31, 1:15:00 PM");
    }

    #endregion

    #region Private Methods

    private static Tick[] CreateTicks(DateTimeOffset start, double first, double last, double width)
    {
        using var paint = Paint.NewDisposablePaint();
        var ticks = new ClockTicks(new ChartClock(start, Berlin), German);

        ticks.Regenerate(new CoordinateRange(first, last), Edge.Bottom, new PixelLength((float)width), paint, new LabelStyle());

        return ticks.Ticks;
    }

    #endregion
}
