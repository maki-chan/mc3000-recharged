namespace Mc3000Recharged.Core.Protocol.Layouts;

/// <summary>Byte positions that all requests have in common. The checksum and the end marker follow the data.</summary>
internal static class RequestLayout
{
    #region Constants

    internal const int Start = 0;

    /// <summary>Holds the number of bytes from the command up to and including the checksum.</summary>
    internal const int Length = 1;

    internal const int Command = 2;

    /// <summary>Always 0.</summary>
    internal const int Reserved = 3;

    internal const int Data = 4;

    /// <summary>Requests for a single slot start their data with its index.</summary>
    internal const int Slot = Data;

    /// <summary>The command, the reserved byte and the checksum are counted by <see cref="Length"/> as well.</summary>
    internal const int CountedBytesBesidesData = 3;

    /// <summary>Number of <see cref="Frame.End"/> bytes after the checksum.</summary>
    internal const int EndMarkerLength = 2;

    #endregion
}
