namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The times of some readings in a row. They can be thinned out, so that only the first and the last time of each block of readings are
/// left. The times between them are estimated.
/// </summary>
internal sealed class TimeChunk
{
    #region Constants

    /// <summary>The chunk has 2 to the power of this number of readings, which are always thinned out together.</summary>
    internal const int SizeBits = 12;

    internal const int Size = 1 << SizeBits;

    /// <summary>The smallest blocks have 32 readings. Less would hardly save any memory.</summary>
    internal const int FirstLevel = 5;

    /// <summary>
    /// The largest blocks have as many readings as a chunk. They need so little memory that more than a year fits even into the
    /// lowest limit.
    /// </summary>
    internal const int LastLevel = SizeBits;

    #endregion

    #region Fields

    /// <summary>All times, or the first and the last time of each block.</summary>
    private double[] _times = new double[Size];

    private double? _nextDuration;

    #endregion

    #region Properties

    /// <summary>The blocks have 2 to the power of this number of readings. 0 if there is still every reading.</summary>
    internal int Level { get; private set; }

    internal bool CanThinOut => Level < LastLevel;

    internal int NextLevel => Level == 0 ? FirstLevel : Level + 1;

    /// <summary>The duration of the longest block after the chunk was thinned out, in seconds. The chunk has to be full.</summary>
    internal double NextDuration => _nextDuration ??= GetLongestDuration(NextLevel);

    internal long Bytes => (long)_times.Length * sizeof(double);

    internal double this[int offset]
    {
        get
        {
            if (Level == 0)
            {
                return _times[offset];
            }

            var (block, position) = Math.DivRem(offset, 1 << Level);

            return double.Lerp(_times[block * 2], _times[(block * 2) + 1], (double)position / ((1 << Level) - 1));
        }
        set => _times[offset] = value;
    }

    #endregion

    #region Internal Methods

    /// <summary>Goes on to <see cref="NextLevel"/>.</summary>
    internal void ThinOut()
    {
        var level = NextLevel;
        var times = new double[(Size >> level) * 2];

        for (var block = 0; block < Size >> level; block++)
        {
            (times[block * 2], times[(block * 2) + 1]) = GetEnds(level, block);
        }

        _times = times;
        _nextDuration = null;
        Level = level;
    }

    #endregion

    #region Private Methods

    private (double First, double Last) GetEnds(int level, int block) => (this[block << level], this[((block + 1) << level) - 1]);

    private double GetLongestDuration(int level)
    {
        return Enumerable.Range(0, Size >> level).Select(block => GetEnds(level, block)).Max(ends => ends.Last - ends.First);
    }

    #endregion
}
