using Avalonia;
using Mc3000Recharged.App.Charts;

namespace Mc3000Recharged.App.ChartTests;

public sealed class VoltageHistoryTests
{
    #region Fields

    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    #endregion

    #region Public Methods

    [Fact]
    public void GetCurve_LessThanTwoPoints_ReturnsNull()
    {
        var history = new VoltageHistory();
        history.Add(Start, 3700);
        history.Add(Start.AddMilliseconds(800), 3700);

        var curve = history.GetCurve(null);

        curve.Should().BeNull();
    }

    [Fact]
    public void GetCurve_RisingVoltage_GoesFromLowestToHighest()
    {
        var history = Create(seconds: 1000, second => 3000 + second);

        var curve = GetPositions(history, null);

        curve.Count.Should().BeInRange(120, 241);
        curve[0].X.Should().BeInRange(0, 0.01);
        curve[0].Y.Should().BeApproximately(0, 0.001);
        curve[^1].X.Should().Be(1);
        curve[^1].Y.Should().BeApproximately(1, 0.001);
        curve.Select(point => point.X).Should().BeInAscendingOrder();
    }

    [Fact]
    public void GetCurve_SmallChanges_StaysInTheMiddle()
    {
        var history = Create(seconds: 100, second => 3700 + (second % 2));

        var curve = GetPositions(history, null);

        curve.Should().AllSatisfy(point => point.Y.Should().BeInRange(0.45, 0.55));
    }

    [Fact]
    public void GetCurve_Range_LeavesOutOlderValues()
    {
        var history = Create(seconds: 7200, second => second < 3000 ? 1000 : 4000);

        var everything = GetPositions(history, null);
        var lastHour = GetPositions(history, TimeSpan.FromHours(1));

        everything.Should().Contain(point => point.Y < 0.1);
        lastHour.Should().AllSatisfy(point => point.Y.Should().BeApproximately(0.5, 0.001));
    }

    [Fact]
    public void Add_ManyDays_AveragesOnlyOldValues()
    {
        const int seconds = 500_000;

        var history = Create(seconds, second => second / 100);
        var everything = history.GetCurve(null)?.Points ?? [];
        var lastDay = history.GetCurve(TimeSpan.FromDays(1))?.Points ?? [];

        history.Count.Should().BeLessThanOrEqualTo(200_000);
        everything[0].Should().Be(new Point(0, 0));
        everything[^1].X.Should().BeInRange(seconds - 1, seconds);
        everything.Should().HaveCountGreaterThan(100).And.OnlyContain(point => Math.Abs(point.Y - (point.X / 100)) < 1);
        lastDay.Should().HaveCountGreaterThan(100).And.OnlyContain(point => Math.Abs(point.Y - (point.X / 100)) < 1);
    }

    [Fact]
    public void Add_SeveralValuesPerSecond_KeepsFirstOne()
    {
        var history = new VoltageHistory();
        history.Add(Start, 1000);
        var isNew = history.Add(Start.AddSeconds(0.95), 2000);

        var isNewTooSoon = history.Add(Start.AddSeconds(1.2), 4000);
        var curve = history.GetCurve(null);

        isNew.Should().BeTrue();
        isNewTooSoon.Should().BeFalse();
        (curve?.Points).Should().Equal(new Point(0, 1000), new Point(0.95, 2000));
    }

    [Theory]
    [InlineData(3, 0.95, null)]
    [InlineData(3, 1.05, null)]
    [InlineData(300, 0.95, null)]
    [InlineData(5000, 0.95, null)]
    [InlineData(5000, 0.95, 1.0)]
    [InlineData(5000, 1.05, 1.0)]
    public void GetCurve_AnyDistanceOfValues_StartsAtLeftEdge(int count, double seconds, double? hours)
    {
        var history = new VoltageHistory();

        for (var index = 0; index < count; index++)
        {
            history.Add(Start.AddSeconds(index * seconds), 3700);
        }

        var curve = GetPositions(history, hours is { } range ? TimeSpan.FromHours(range) : null);

        curve[0].X.Should().BeApproximately(0, 1e-9);
        curve[^1].X.Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void GetCurve_GapAtStartOfRange_StartsAtLeftEdge()
    {
        var history = new VoltageHistory();
        history.Add(Start, 3700);
        history.Add(Start.AddMinutes(100), 3700);
        history.Add(Start.AddMinutes(101), 3700);

        var curve = GetPositions(history, TimeSpan.FromHours(1));

        curve[0].X.Should().BeApproximately(0, 1e-9);
    }

    [Fact]
    public void GetCurve_FewValues_KeepsEachOne()
    {
        var history = new VoltageHistory();
        history.Add(Start, 3700);
        history.Add(Start.AddSeconds(0.95), 3710);
        history.Add(Start.AddSeconds(1.9), 3720);

        var curve = history.GetCurve(null);

        (curve?.Points).Should().Equal(new Point(0, 3700), new Point(0.95, 3710), new Point(1.9, 3720));
    }

    [Fact]
    public void GetCurve_NextValue_KeepsOlderPoints()
    {
        var history = Create(seconds: 5000, second => 3000 + (second % 300));
        var before = history.GetCurve(TimeSpan.FromHours(1));

        history.Add(Start.AddSeconds(5000), 3000);
        var after = history.GetCurve(TimeSpan.FromHours(1));

        // The last points still change, because their column is not complete yet.
        (after?.Points).Should().Contain(before?.Points.Skip(2).SkipLast(2));
    }

    #endregion

    #region Private Methods

    private static IReadOnlyList<Point> GetPositions(VoltageHistory history, TimeSpan? range)
    {
        return history.GetCurve(range) is { } curve ? curve.GetPositions(curve.View) : [];
    }

    private static VoltageHistory Create(int seconds, Func<int, int> getMillivolts)
    {
        var history = new VoltageHistory();

        for (var second = 0; second < seconds; second++)
        {
            history.Add(Start.AddSeconds(second), getMillivolts(second));
        }

        return history;
    }

    #endregion
}
