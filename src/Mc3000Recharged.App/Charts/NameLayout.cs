namespace Mc3000Recharged.App.Charts;

/// <summary>Finds room for the names of the curves.</summary>
internal static class NameLayout
{
    #region Constants

    /// <summary>The height of one name in pixels.</summary>
    internal const float Height = 15;

    #endregion

    #region Internal Methods

    /// <summary>
    /// Moves names up or down if they would overlap. All others stay next to the end of their curve. Returns the middle of each name.
    /// </summary>
    /// <param name="names">From top to bottom.</param>
    /// <param name="top">The highest place for the middle of a name.</param>
    /// <param name="bottom">The lowest place for the middle of a name.</param>
    internal static IReadOnlyList<float> Spread(IReadOnlyList<NamePosition> names, float top, float bottom)
    {
        var positions = names.Select(name => name.Y).ToArray();

        for (var index = 0; index < positions.Length; index++)
        {
            positions[index] = Math.Max(positions[index], top);

            for (var above = 0; above < index; above++)
            {
                if (names[index].IsInSameColumn(names[above]))
                {
                    positions[index] = Math.Max(positions[index], positions[above] + Height);
                }
            }
        }

        for (var index = positions.Length - 1; index >= 0; index--)
        {
            positions[index] = Math.Min(positions[index], bottom);

            for (var below = index + 1; below < positions.Length; below++)
            {
                if (names[index].IsInSameColumn(names[below]))
                {
                    positions[index] = Math.Min(positions[index], positions[below] - Height);
                }
            }
        }

        return positions;
    }

    #endregion
}
