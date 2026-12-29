namespace Mc3000Recharged.App.Charts;

/// <summary>
/// A list that only grows, in chunks of a fixed size. A normal list would copy everything when it is full, which takes noticeable
/// time after many hours, and twice the memory.
/// </summary>
internal sealed class ChunkedList<T>
{
    #region Constants

    private const int ChunkBits = 12;
    private const int ChunkSize = 1 << ChunkBits;

    #endregion

    #region Fields

    private readonly List<T[]> _chunks = [];

    #endregion

    #region Properties

    internal int Count { get; private set; }

    internal T this[int index]
    {
        get => _chunks[index >> ChunkBits][index & (ChunkSize - 1)];
        set => _chunks[index >> ChunkBits][index & (ChunkSize - 1)] = value;
    }

    #endregion

    #region Internal Methods

    internal void Add(T item)
    {
        if (Count >> ChunkBits == _chunks.Count)
        {
            _chunks.Add(new T[ChunkSize]);
        }

        Count++;
        this[Count - 1] = item;
    }

    #endregion
}
