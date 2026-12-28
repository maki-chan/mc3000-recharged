namespace Mc3000Recharged.App.Charts;

/// <summary>The rectangle inside the axes, and which times and values of one quantity it shows.</summary>
/// <param name="Left">The left edge in pixels.</param>
/// <param name="Top">The upper edge in pixels.</param>
/// <param name="Right">The right edge in pixels.</param>
/// <param name="Bottom">The lower edge in pixels.</param>
/// <param name="Start">The time at the left edge in seconds.</param>
/// <param name="End">The time at the right edge in seconds.</param>
/// <param name="Lowest">The value at the lower edge.</param>
/// <param name="Highest">The value at the upper edge.</param>
internal readonly record struct PlotArea(
    float Left, float Top, float Right, float Bottom, double Start, double End, double Lowest, double Highest)
{
    #region Internal Methods

    internal float GetX(double seconds) => Left + (float)((seconds - Start) / (End - Start) * (Right - Left));

    /// <summary>Returns the width of a time in pixels.</summary>
    internal double GetWidth(double seconds) => seconds / (End - Start) * (Right - Left);

    /// <summary>Returns the time in seconds that has a width in pixels.</summary>
    internal double GetDuration(double width) => width / (Right - Left) * (End - Start);

    internal float GetY(double value) => Bottom - (float)((value - Lowest) / (Highest - Lowest) * (Bottom - Top));

    #endregion
}
