namespace Mc3000Recharged.Core.Enums;

/// <summary>When the trickle current is applied. Values read from the charger can be outside this list.</summary>
public enum TrickleTime : byte
{
    Off = 0,
    End = 1,
    Rest = 2,
}

/// <summary>Tells known values from unknown ones.</summary>
public static class TrickleTimeExtensions
{
    extension(TrickleTime trickleTime)
    {
        #region Properties

        /// <summary>False if the charger reported a value that this library does not know.</summary>
        public bool IsKnown => Enum.IsDefined(trickleTime);

        #endregion
    }
}
