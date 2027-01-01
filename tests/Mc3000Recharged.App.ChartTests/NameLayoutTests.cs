using Mc3000Recharged.App.Charts;

namespace Mc3000Recharged.App.ChartTests;

public sealed class NameLayoutTests
{
    #region Constants

    private const float Top = 0;
    private const float Bottom = 200;

    #endregion

    #region Public Methods

    /// <summary>A short and a long recording with almost the same voltage.</summary>
    [Fact]
    public void Spread_SameHeightButFarApart_StayNextToTheirCurves()
    {
        var positions = NameLayout.Spread([new NamePosition(300, 470, 11), new NamePosition(890, 1070, 12), new NamePosition(890, 950, 190)], Top, Bottom);

        positions.Should().Equal(11, 12, 190);
    }

    [Fact]
    public void Spread_SameColumn_MovesOnlyTheOverlappingNames()
    {
        var positions = NameLayout.Spread([new NamePosition(0, 100, 50), new NamePosition(90, 150, 52), new NamePosition(120, 200, 55)], Top, Bottom);

        positions.Should().Equal(50, 65, 80);
    }

    [Fact]
    public void Spread_AtTheLowerEdge_MovesTheOthersUp()
    {
        var positions = NameLayout.Spread([new NamePosition(0, 100, 198), new NamePosition(0, 100, 199), new NamePosition(300, 400, 199)], Top, Bottom);

        positions.Should().Equal(185, 200, 199);
    }

    #endregion
}
