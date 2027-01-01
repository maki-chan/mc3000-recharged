namespace Mc3000Recharged.App.Charts;

/// <summary>Where the name of a curve should be, in pixels.</summary>
/// <param name="Left">Its left edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Y">Its middle, which is at the height of the curve.</param>
internal readonly record struct NamePosition(float Left, float Right, float Y)
{
    #region Internal Methods

    /// <summary>True if one of them would be above or below the other one. Otherwise, both can have the same height.</summary>
    internal bool IsInSameColumn(NamePosition other) => Left < other.Right && other.Left < Right;

    #endregion
}
