using Mc3000Recharged.App.Charts;

namespace Mc3000Recharged.App.ChartTests;

public sealed class DashPatternTests
{
    #region Public Methods

    [Fact]
    public void Constructor_NoLengths_IsSolid()
    {
        var pattern = new DashPattern([], 100);

        pattern.Skip(50);

        pattern.IsSolid.Should().BeTrue();
        pattern.IsVisible.Should().BeTrue();
        pattern.Remaining.Should().Be(float.PositiveInfinity);
    }

    [Theory]
    [InlineData(0, true, 8)]
    [InlineData(5, true, 3)]
    [InlineData(8, false, 4)]
    [InlineData(11, false, 1)]
    [InlineData(12, true, 8)]
    [InlineData(125, true, 3)]
    [InlineData(-1, false, 1)]
    [InlineData(-25, false, 1)]
    public void Constructor_Offset_BeginsInTheRightDashOrGap(float offset, bool isVisible, float remaining)
    {
        var pattern = new DashPattern([8, 4], offset);

        pattern.IsVisible.Should().Be(isVisible);
        pattern.Remaining.Should().BeApproximately(remaining, 0.001f);
    }

    [Fact]
    public void Next_EndOfThePattern_BeginsAgain()
    {
        var pattern = new DashPattern([9, 3, 2, 3], 0);
        var lengths = new List<(bool, float)>();

        for (var index = 0; index < 5; index++)
        {
            lengths.Add((pattern.IsVisible, pattern.Remaining));
            pattern.Next();
        }

        lengths.Should().Equal((true, 9), (false, 3), (true, 2), (false, 3), (true, 9));
    }

    #endregion
}
