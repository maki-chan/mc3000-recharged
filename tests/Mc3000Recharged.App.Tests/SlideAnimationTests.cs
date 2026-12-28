using Mc3000Recharged.App.Controls;

namespace Mc3000Recharged.App.Tests;

public sealed class SlideAnimationTests
{
    #region Fields

    /// <summary>The time of the first frame does not matter.</summary>
    private static readonly TimeSpan FrameTime = TimeSpan.FromHours(1);

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Move_NotAnimated_IsThereAtOnce(bool isInside, double expected)
    {
        var animation = new SlideAnimation();
        animation.Move(!isInside, isAnimated: false);

        animation.Move(isInside, isAnimated: false);

        animation.Position.Should().Be(expected);
        animation.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void Advance_WholeDuration_OnlyMovesForward()
    {
        var animation = new SlideAnimation();
        animation.Move(isInside: true, isAnimated: true);
        var positions = new List<double> { animation.Position };

        for (var frame = 0; frame <= 10; frame++)
        {
            animation.Advance(FrameTime + (SlideAnimation.Duration * frame / 10));
            positions.Add(animation.Position);
        }

        positions[1].Should().Be(0);
        positions.Skip(1).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        positions[^1].Should().Be(1);
        animation.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void Move_StillMoving_TurnsAroundWithoutJump()
    {
        var animation = new SlideAnimation();
        animation.Move(isInside: true, isAnimated: true);
        animation.Advance(FrameTime);
        animation.Advance(FrameTime + (SlideAnimation.Duration / 4));
        var before = animation.Position;

        animation.Move(isInside: false, isAnimated: true);
        animation.Advance(FrameTime + SlideAnimation.Duration);
        var after = animation.Position;
        animation.Advance(FrameTime + (SlideAnimation.Duration * 2));

        before.Should().BeInRange(0.1, 0.9);
        after.Should().Be(before);
        animation.Position.Should().Be(0);
        animation.IsRunning.Should().BeFalse();
    }

    #endregion
}
