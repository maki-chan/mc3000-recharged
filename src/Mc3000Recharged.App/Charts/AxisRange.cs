namespace Mc3000Recharged.App.Charts;

/// <summary>The visible values of a vertical axis.</summary>
/// <param name="Lowest">The value at the lower edge.</param>
/// <param name="Highest">The value at the upper edge.</param>
/// <param name="Step">The distance between two labels.</param>
internal readonly record struct AxisRange(double Lowest, double Highest, double Step)
{
    #region Properties

    internal double Span => Highest - Lowest;

    #endregion
}
