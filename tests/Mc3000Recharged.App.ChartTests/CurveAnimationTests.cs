using Avalonia;
using Mc3000Recharged.App.Charts;

namespace Mc3000Recharged.App.ChartTests;

public sealed class CurveAnimationTests
{
    #region Fields

    private static readonly TimeSpan FrameTime = TimeSpan.FromMinutes(5);

    #endregion

    #region Public Methods

    [Fact]
    public void Show_FirstCurve_GrowsFromLeftToRight()
    {
        var animation = new CurveAnimation();
        var curve = CreateCurve(2);

        animation.Show(curve, isAnimated: true);
        var before = GetPositions(animation);
        AdvanceToHalf(animation);
        var tip = GetPositions(animation)[^1];

        before.Should().BeEmpty();
        tip.X.Should().BeInRange(0.1, 0.99);
        animation.View.End.Should().Be(curve.View.End);
    }

    [Fact]
    public void Show_NextPoint_StartsWithSamePictureAndEndsWithNewOne()
    {
        var animation = CreateFinished(CreateCurve(5));
        var before = GetPositions(animation);
        var next = CreateCurve(6);

        animation.Show(next, isAnimated: true);
        animation.Advance(FrameTime);
        var first = GetPositions(animation);
        animation.Advance(FrameTime + CurveAnimation.Duration);

        first.Should().Equal(before, (x, y) => Math.Abs(x.X - y.X) < 0.001 && Math.Abs(x.Y - y.Y) < 0.001);
        animation.IsRunning.Should().BeFalse();
        animation.View.Should().Be(next.View);
    }

    [Fact]
    public void Advance_NextPoint_MovesOlderPointsLeftAndKeepsTipAtTheEdge()
    {
        var animation = CreateFinished(CreateCurve(5));
        var before = GetPositions(animation);

        animation.Show(CreateCurve(6), isAnimated: true);
        AdvanceToHalf(animation);
        var half = GetPositions(animation);

        half[1].X.Should().BeInRange(1 / 5.0, before[1].X - 0.001);
        half[^1].X.Should().BeApproximately(1, 0.001);
        half.Should().AllSatisfy(point => point.Y.Should().BeInRange(-0.001, 1.001));
    }

    [Fact]
    public void Show_WhileMoving_GoesOnFromCurrentPosition()
    {
        var animation = CreateFinished(CreateCurve(5));
        animation.Show(CreateCurve(6), isAnimated: true);
        AdvanceToHalf(animation);
        var position = animation.View;
        var last = CreateCurve(7);

        animation.Show(last, isAnimated: true);
        animation.Advance(FrameTime);
        var start = animation.View;
        animation.Advance(FrameTime + CurveAnimation.Duration);

        start.Should().Be(position);
        animation.View.Should().Be(last.View);
        animation.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void Show_NotAnimated_ShowsNewCurveAtOnce()
    {
        var animation = CreateFinished(CreateCurve(5));
        var next = CreateCurve(6);

        animation.Show(next, isAnimated: false);

        animation.IsRunning.Should().BeFalse();
        animation.View.Should().Be(next.View);
    }

    [Fact]
    public void Show_OtherRange_ShowsNewCurveAtOnce()
    {
        var animation = CreateFinished(CreateCurve(5));
        var next = CreateCurve(6) with { Range = TimeSpan.FromHours(1) };

        animation.Show(next, isAnimated: true);

        animation.IsRunning.Should().BeFalse();
        animation.View.Should().Be(next.View);
    }

    [Fact]
    public void Show_ChangeSmallerThanPixel_DoesNotAnimate()
    {
        var animation = CreateFinished(CreateCurve(5000, stepMv: 0));

        animation.Show(CreateCurve(5001, stepMv: 0), isAnimated: true);

        animation.IsRunning.Should().BeFalse();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(120)]
    [InlineData(5000)]
    public void Advance_FullRange_KeepsCurveAtBothEdges(int secondsPerPoint)
    {
        var history = new VoltageHistory();
        var animation = new CurveAnimation();
        var edges = new List<(double Left, double Right)>();
        var time = FrameTime;

        // Enough points to fill the range. The next one always arrives before the movement has ended.
        for (var index = 0; index < 4000; index++)
        {
            history.Add(DateTimeOffset.UnixEpoch.AddSeconds(index * secondsPerPoint), 3000 + (index % 100));

            if (index < 3900)
            {
                continue;
            }

            animation.Show(history.GetCurve(TimeSpan.FromHours(1)), index > 3900);

            for (var frame = 0; frame < 4; frame++)
            {
                var positions = GetPositions(animation);
                edges.Add((positions[0].X, positions[^1].X));
                time += CurveAnimation.Duration / 10;
                animation.Advance(time);
            }
        }

        edges.Should().AllSatisfy(edge =>
        {
            edge.Left.Should().BeApproximately(0, 1e-6);
            edge.Right.Should().BeApproximately(1, 1e-6);
        });
    }

    #endregion

    #region Private Methods

    private static CurveAnimation CreateFinished(VoltageCurve curve)
    {
        var animation = new CurveAnimation();
        animation.Show(curve, isAnimated: false);

        return animation;
    }

    private static void AdvanceToHalf(CurveAnimation animation)
    {
        animation.Advance(FrameTime);
        animation.Advance(FrameTime + (CurveAnimation.Duration / 2));
    }

    private static IReadOnlyList<Point> GetPositions(CurveAnimation animation) => animation.Curve?.GetPositions(animation.View) ?? [];

    /// <summary>Creates a rising curve with one value per second.</summary>
    private static VoltageCurve CreateCurve(int seconds, int stepMv = 100)
    {
        var history = new VoltageHistory();

        for (var second = 0; second < seconds; second++)
        {
            history.Add(DateTimeOffset.UnixEpoch.AddSeconds(second), 3000 + (second * stepMv));
        }

        var curve = history.GetCurve(null);
        curve.Should().NotBeNull();

        return curve;
    }

    #endregion
}
