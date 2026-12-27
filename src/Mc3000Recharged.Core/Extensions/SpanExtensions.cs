using System.Buffers.Binary;

namespace Mc3000Recharged.Core.Extensions;

/// <summary>Writes the number formats of the charger.</summary>
internal static class SpanExtensions
{
    extension(Span<byte> data)
    {
        #region Internal Methods

        /// <summary>Writes a 16-bit value in the byte order of the charger (big-endian).</summary>
        /// <exception cref="OverflowException">The value does not fit into 16 bits.</exception>
        internal void WriteUInt16(int offset, int value)
        {
            BinaryPrimitives.WriteUInt16BigEndian(data[offset..], checked((ushort)value));
        }

        #endregion
    }
}
