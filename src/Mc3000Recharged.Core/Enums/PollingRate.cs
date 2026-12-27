namespace Mc3000Recharged.Core.Enums;

/// <summary>How often a client polls while monitoring. Each poll reads one slot, and the slots take turns.</summary>
public enum PollingRate
{
    /// <summary>A poll every 250 ms, so each slot is read once per second. The official software does the same.</summary>
    Standard = 0,

    /// <summary>A poll every 100 ms, so each slot is read 2.5 times per second.</summary>
    HighResolution = 1,

    /// <summary>
    /// A poll every 50 ms, so each slot is read 5 times per second. Not recommended: according to firmware 1.27, the
    /// charger already averages its measurements over about 1.3 seconds, so this mostly means more requests.
    /// </summary>
    HighestResolution = 2,
}

/// <summary>The timing of the polling rates.</summary>
public static class PollingRateExtensions
{
    #region Constants

    private const int StandardIntervalMs = 250;
    private const int HighResolutionIntervalMs = 100;
    private const int HighestResolutionIntervalMs = 50;

    #endregion

    extension(PollingRate rate)
    {
        #region Properties

        /// <summary>Time between two polls.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The polling rate is unknown.</exception>
        public TimeSpan Interval
        {
            get
            {
                var milliseconds = rate switch
                {
                    PollingRate.Standard => StandardIntervalMs,
                    PollingRate.HighResolution => HighResolutionIntervalMs,
                    PollingRate.HighestResolution => HighestResolutionIntervalMs,
                    _ => throw new ArgumentOutOfRangeException(nameof(rate), rate, "Unknown polling rate."),
                };

                return TimeSpan.FromMilliseconds(milliseconds);
            }
        }

        #endregion
    }
}
