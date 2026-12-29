using System.Runtime.CompilerServices;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// A list that only grows, in chunks of a fixed size. A normal list would copy everything when it is full, which takes noticeable
/// time after many hours, and twice the memory. Single chunks can be removed without moving the other items.
/// </summary>
/// <param name="chunkBits">A chunk has 2 to the power of this number of items.</param>
internal sealed class ChunkedList<T>(int chunkBits)
{
    #region Constants

    /// <summary>The memory for a chunk itself and the reference to it. Without it, many small chunks would need more than expected.</summary>
    private const int ChunkOverhead = 32;

    #endregion

    #region Fields

    /// <summary>Null for each chunk that was removed.</summary>
    private readonly List<T[]?> _chunks = [];

    #endregion

    #region Properties

    /// <summary>The number of items that were added, including the removed ones.</summary>
    internal int Count { get; private set; }

    /// <summary>The memory for the items.</summary>
    internal long Bytes { get; private set; }

    /// <summary>The item must not be in a removed chunk.</summary>
    internal T this[int index]
    {
        get => GetChunk(index)[index & (ChunkSize - 1)];
        private set => GetChunk(index)[index & (ChunkSize - 1)] = value;
    }

    private int ChunkSize => 1 << chunkBits;

    private long ChunkBytes => ((long)ChunkSize * Unsafe.SizeOf<T>()) + ChunkOverhead;

    #endregion

    #region Internal Methods

    internal void Add(T item)
    {
        if (Count >> chunkBits == _chunks.Count)
        {
            _chunks.Add(new T[ChunkSize]);
            Bytes += ChunkBytes;
        }

        Count++;
        this[Count - 1] = item;
    }

    internal bool HasChunk(int chunk) => _chunks[chunk] is not null;

    /// <summary>Frees the memory of a full chunk.</summary>
    internal void RemoveChunk(int chunk)
    {
        if (HasChunk(chunk))
        {
            _chunks[chunk] = null;
            Bytes -= ChunkBytes;
        }
    }

    #endregion

    #region Private Methods

    private T[] GetChunk(int index)
    {
        return _chunks[index >> chunkBits] ?? throw new InvalidOperationException($"The item {index} was removed.");
    }

    #endregion
}
