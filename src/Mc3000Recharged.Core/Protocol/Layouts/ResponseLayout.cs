namespace Mc3000Recharged.Core.Protocol.Layouts;

/// <summary>Byte positions that the responses have in common.</summary>
internal static class ResponseLayout
{
    #region Constants

    internal const int Command = 0;

    /// <summary>Only in live data and settings responses.</summary>
    internal const int Slot = 1;

    /// <summary>
    /// The sum of all other bytes, but only in live data and settings responses. A real charger leaves the last byte of
    /// its previous response here when it sends a system response.
    /// </summary>
    internal const int Checksum = Frame.Length - 1;

    #endregion
}
