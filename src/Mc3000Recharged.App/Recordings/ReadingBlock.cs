using System.IO.Compression;

namespace Mc3000Recharged.App.Recordings;

/// <summary>
/// Turns readings into bytes and back. The values of each kind follow each other as differences, which are small numbers that can be
/// compressed well. Nothing is lost.
/// </summary>
internal static class ReadingBlock
{
    #region Constants

    private const byte Uncompressed = 0;
    private const byte Compressed = 1;

    /// <summary>The charger measures capacities and temperatures in tenths.</summary>
    private const decimal TenthsPerUnit = 10;

    private const long NoResistance = -1;

    /// <summary>The position of the sign in a number with 64 bits.</summary>
    private const int SignShift = 63;

    #endregion

    #region Fields

    /// <summary>The order is a part of the format, and <see cref="Create"/> has to use the same one.</summary>
    private static readonly Func<RecordedReading, long>[] Columns =
    [
        reading => reading.TimeMs,
        reading => reading.Step,
        reading => reading.IsAfterGap ? 1 : 0,
        reading => reading.ElapsedSeconds,
        reading => reading.VoltageMv,
        reading => reading.CurrentMa,
        reading => ToTenths(reading.CapacityMah),
        reading => reading.EnergyMwh,
        reading => reading.PowerMw,
        reading => ToTenths(reading.BatteryTemperatureC),
        reading => ToTenths(reading.ChargerTemperatureC),
        reading => reading.ResistanceMilliohm ?? NoResistance,
    ];

    #endregion

    #region Internal Methods

    /// <param name="readings">The readings in their order.</param>
    /// <param name="isCompressed">False for a few readings, which compressing would hardly make smaller.</param>
    internal static byte[] Encode(IReadOnlyList<RecordedReading> readings, bool isCompressed)
    {
        using var content = new MemoryStream();
        using var writer = new BinaryWriter(content);
        writer.Write7BitEncodedInt(readings.Count);

        foreach (var column in Columns)
        {
            var previous = 0L;

            foreach (var reading in readings)
            {
                var value = column(reading);
                writer.Write7BitEncodedInt64(MoveSignToEnd(value - previous));
                previous = value;
            }
        }

        writer.Flush();

        return isCompressed ? [Compressed, .. Compress(content.ToArray())] : [Uncompressed, .. content.ToArray()];
    }

    /// <exception cref="InvalidDataException">The bytes are damaged.</exception>
    internal static IReadOnlyList<RecordedReading> Decode(byte[] bytes)
    {
        try
        {
            using var content = Open(bytes);
            using var reader = new BinaryReader(content);
            var count = reader.Read7BitEncodedInt();

            // Every value needs at least one byte. A damaged number must not reserve a lot of memory.
            if (count < 0 || count > content.Length)
            {
                throw new InvalidDataException("The number of readings is damaged.");
            }

            var columns = Columns.Select(_ => ReadColumn(reader, count)).ToArray();

            return [.. Enumerable.Range(0, count).Select(row => Create([.. columns.Select(column => column[row])]))];
        }
        catch (Exception exception) when (exception is EndOfStreamException or FormatException or InvalidOperationException or OverflowException)
        {
            throw new InvalidDataException("The readings are damaged.", exception);
        }
    }

    #endregion

    #region Private Methods

    private static byte[] Compress(byte[] content)
    {
        using var result = new MemoryStream();

        // Only complete after it was disposed.
        using (var stream = new BrotliStream(result, CompressionLevel.Optimal, leaveOpen: true))
        {
            stream.Write(content);
        }

        return result.ToArray();
    }

    private static MemoryStream Open(byte[] bytes)
    {
        switch (bytes.FirstOrDefault(byte.MaxValue))
        {
            case Uncompressed:
                return new MemoryStream(bytes, 1, bytes.Length - 1);

            case Compressed:
                using (var stream = new BrotliStream(new MemoryStream(bytes, 1, bytes.Length - 1), CompressionMode.Decompress))
                {
                    var content = new MemoryStream();
                    stream.CopyTo(content);
                    content.Position = 0;

                    return content;
                }

            default:
                throw new InvalidDataException("The format of the readings is unknown.");
        }
    }

    private static long[] ReadColumn(BinaryReader reader, int count)
    {
        var values = new long[count];
        var previous = 0L;

        for (var row = 0; row < count; row++)
        {
            previous += MoveSignToStart(reader.Read7BitEncodedInt64());
            values[row] = previous;
        }

        return values;
    }

    /// <param name="values">One value of each column.</param>
    private static RecordedReading Create(long[] values)
    {
        var index = 0;

        return new RecordedReading
        {
            TimeMs = values[index++],
            Step = checked((int)values[index++]),
            IsAfterGap = values[index++] != 0,
            ElapsedSeconds = checked((int)values[index++]),
            VoltageMv = checked((int)values[index++]),
            CurrentMa = checked((int)values[index++]),
            CapacityMah = values[index++] / TenthsPerUnit,
            EnergyMwh = checked((int)values[index++]),
            PowerMw = checked((int)values[index++]),
            BatteryTemperatureC = values[index++] / TenthsPerUnit,
            ChargerTemperatureC = values[index++] / TenthsPerUnit,
            ResistanceMilliohm = values[index] == NoResistance ? null : checked((int)values[index]),
        };
    }

    private static long ToTenths(decimal value) => decimal.ToInt64(decimal.Round(value * TenthsPerUnit));

    /// <summary>Small negative numbers would need as many bytes as very large ones otherwise.</summary>
    private static long MoveSignToEnd(long value) => (value << 1) ^ (value >> SignShift);

    private static long MoveSignToStart(long value) => (long)((ulong)value >> 1) ^ -(value & 1);

    #endregion
}
