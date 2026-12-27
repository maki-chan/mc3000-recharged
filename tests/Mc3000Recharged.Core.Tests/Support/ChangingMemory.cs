using System.Buffers;

namespace Mc3000Recharged.Core.Tests.Support;

/// <summary>Returns valid content the first time it is read, and other content after that.</summary>
internal sealed class ChangingMemory(byte[] first, byte[] later) : MemoryManager<byte>
{
    #region Fields

    private int _reads;

    #endregion

    #region Properties

    public override Memory<byte> Memory => CreateMemory(first.Length);

    #endregion

    #region Public Methods

    public override Span<byte> GetSpan() => _reads++ == 0 ? first : later;

    public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();

    public override void Unpin()
    {
    }

    #endregion

    #region Protected Methods

    protected override void Dispose(bool disposing)
    {
    }

    #endregion
}
