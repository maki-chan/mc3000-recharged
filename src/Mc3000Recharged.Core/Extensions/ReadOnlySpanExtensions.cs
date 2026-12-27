using System.Buffers.Binary;

namespace Mc3000Recharged.Core.Extensions;

/// <summary>Reads the number formats of the charger.</summary>
internal static class ReadOnlySpanExtensions
{
    extension(ReadOnlySpan<byte> data)
    {
        #region Internal Methods

        /// <summary>Sum of all bytes modulo 256, the basis of all checksums of the charger.</summary>
        internal byte SumModulo256()
        {
            var sum = 0;

            foreach (var value in data)
            {
                sum = unchecked(sum + value);
            }

            return unchecked((byte)sum);
        }

        /// <summary>Reads a 16-bit value in the byte order of the charger (big-endian).</summary>
        internal ushort ReadUInt16(int offset) => BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);

        #endregion
    }
}
