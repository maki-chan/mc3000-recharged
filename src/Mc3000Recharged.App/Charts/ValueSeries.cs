namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The values of one curve, together with summaries of 8, 16, 32 and more of them. So the time to draw a curve depends on the
/// width of the chart and not on the number of values. The values and the smaller blocks of old readings can be removed.
/// </summary>
internal sealed class ValueSeries
{
    #region Constants

    /// <summary>A block of this level has 8 values. Smaller ones are not stored, because they would need more memory than the values.</summary>
    private const int FirstStoredLevel = 3;

    /// <summary>The larger blocks are never removed. There are so few of them that large chunks would be almost empty.</summary>
    private const int LargeBlockChunkBits = 4;

    /// <summary>Enough for every possible number of values.</summary>
    private const int LevelCount = 31;

    #endregion

    #region Fields

    private readonly ChunkedList<float> _values = new(TimeChunk.SizeBits);

    /// <summary>The blocks of each level, beginning with <see cref="FirstStoredLevel"/>. Each block has twice as many values as one of the level before.</summary>
    private readonly List<ChunkedList<ValueBlock>> _levels = [];

    #endregion

    #region Properties

    internal int Count => _values.Count;

    /// <summary>The memory for the values and the blocks.</summary>
    internal long Bytes => _values.Bytes + _levels.Sum(level => level.Bytes);

    /// <summary>NaN if the value is missing. If it was removed, this is the average of the smallest block that contains it.</summary>
    internal float this[int index]
    {
        get
        {
            var level = GetLevel(index);

            if (level == 0)
            {
                return _values[index];
            }

            var block = GetBlock(level, index >> level);

            return block.IsEmpty ? float.NaN : block.Mean;
        }
    }

    #endregion

    #region Internal Methods

    /// <param name="value">NaN if it is missing, which interrupts the curve.</param>
    internal void Add(float value)
    {
        _values.Add(value);

        for (var level = FirstStoredLevel; level < LevelCount && Count % (1 << level) == 0; level++)
        {
            if (level - FirstStoredLevel == _levels.Count)
            {
                // The chunks of the smaller blocks belong to the same readings as a chunk of values, so that they can be removed together.
                _levels.Add(new ChunkedList<ValueBlock>(level <= TimeChunk.LastLevel ? TimeChunk.SizeBits - level : LargeBlockChunkBits));
            }

            _levels[level - FirstStoredLevel].Add(CreateBlock(level, (Count >> level) - 1));
        }
    }

    /// <summary>True if the block has all of its values.</summary>
    internal bool HasBlock(int level, int index) => level < LevelCount && index < Count >> level;

    /// <summary>True if the block has all of its values, and if all of them are the same. NaN never is.</summary>
    internal bool IsFlat(int level, int index)
    {
        return HasBlock(level, index)
            && GetBlock(level, index) is var block
            && block.Count == 1 << level
            && block.Lowest.Equals(block.Highest);
    }

    /// <summary>Returns the level of the smallest block that contains the value. 0 if the value itself was not removed.</summary>
    internal int GetLevel(int index)
    {
        var chunk = index >> TimeChunk.SizeBits;

        if (_values.HasChunk(chunk))
        {
            return 0;
        }

        var level = TimeChunk.FirstLevel;

        while (!_levels[level - FirstStoredLevel].HasChunk(chunk))
        {
            level++;
        }

        return level;
    }

    /// <summary>Removes the values of a full chunk, and all blocks below a level.</summary>
    internal void ThinOut(int chunk, int level)
    {
        _values.RemoveChunk(chunk);

        foreach (var blocks in _levels.Take(level - FirstStoredLevel))
        {
            blocks.RemoveChunk(chunk);
        }
    }

    /// <param name="level">The block has 2 to the power of this number of values.</param>
    /// <param name="index">The number of blocks of this level before it.</param>
    internal ValueBlock GetBlock(int level, int index)
    {
        return level < FirstStoredLevel ? CreateBlock(level, index) : _levels[level - FirstStoredLevel][index];
    }

    /// <summary>Summarizes all values from the first to the last index. If some of them were removed, their whole blocks are included.</summary>
    internal ValueBlock Summarize(int first, int last)
    {
        var result = default(ValueBlock);
        var index = first;

        while (index <= last)
        {
            var level = GetLevel(index);

            while (index % (2 << level) == 0 && index + (2 << level) - 1 <= last && HasBlock(level + 1, index >> (level + 1)))
            {
                level++;
            }

            result = ValueBlock.Merge(result, GetBlock(level, index >> level));
            index = ((index >> level) + 1) << level;
        }

        return result;
    }

    #endregion

    #region Private Methods

    private ValueBlock CreateBlock(int level, int index)
    {
        return level == 0
            ? ValueBlock.FromValue(_values[index])
            : ValueBlock.Merge(GetBlock(level - 1, index * 2), GetBlock(level - 1, (index * 2) + 1));
    }

    #endregion
}
