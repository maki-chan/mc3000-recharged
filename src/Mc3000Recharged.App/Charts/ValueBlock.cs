namespace Mc3000Recharged.App.Charts;

/// <summary>Summarizes some values in a row. Missing values only count as gaps.</summary>
/// <param name="Count">How many values there are, without the missing ones. Everything else is 0 if there are none.</param>
/// <param name="Lowest">The lowest value.</param>
/// <param name="Highest">The highest value.</param>
/// <param name="Mean">The average.</param>
/// <param name="First">The oldest value.</param>
/// <param name="Last">The latest value.</param>
/// <param name="IsLowestFirst">True if the lowest value is older than the highest one.</param>
/// <param name="StartsWithGap">True if the first value is missing.</param>
/// <param name="EndsWithGap">True if the last value is missing.</param>
internal readonly record struct ValueBlock(
    int Count,
    float Lowest,
    float Highest,
    float Mean,
    float First,
    float Last,
    bool IsLowestFirst,
    bool StartsWithGap = false,
    bool EndsWithGap = false)
{
    #region Properties

    internal bool IsEmpty => Count == 0;

    #endregion

    #region Internal Methods

    /// <param name="value">NaN if it is missing.</param>
    internal static ValueBlock FromValue(float value)
    {
        return float.IsNaN(value)
            ? default(ValueBlock) with { StartsWithGap = true, EndsWithGap = true }
            : new ValueBlock(1, value, value, value, value, value, IsLowestFirst: true);
    }

    internal static ValueBlock Merge(ValueBlock older, ValueBlock newer)
    {
        if (older.IsEmpty)
        {
            return newer with { StartsWithGap = older.StartsWithGap || newer.StartsWithGap };
        }

        if (newer.IsEmpty)
        {
            return older with { EndsWithGap = older.EndsWithGap || newer.EndsWithGap };
        }

        var isLowestOlder = older.Lowest <= newer.Lowest;
        var isHighestOlder = older.Highest >= newer.Highest;
        var count = older.Count + newer.Count;

        return new ValueBlock(
            count,
            Math.Min(older.Lowest, newer.Lowest),
            Math.Max(older.Highest, newer.Highest),
            older.Mean + ((newer.Mean - older.Mean) * newer.Count / count),
            older.First,
            newer.Last,
            isLowestOlder == isHighestOlder ? (isLowestOlder ? older : newer).IsLowestFirst : isLowestOlder,
            older.StartsWithGap,
            newer.EndsWithGap);
    }

    #endregion
}
