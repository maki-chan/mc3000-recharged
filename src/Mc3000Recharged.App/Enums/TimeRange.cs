namespace Mc3000Recharged.App.Enums;

/// <summary>How much of the measured time the curves show.</summary>
internal enum TimeRange
{
    OneHour,
    ThreeHours,
    SixHours,
    TwelveHours,
    OneDay,
    All,
}

/// <summary>Length and name of the time ranges.</summary>
internal static class TimeRangeExtensions
{
    extension(TimeRange range)
    {
        #region Properties

        /// <summary>The longest time to show, or null if there is no limit.</summary>
        internal TimeSpan? Duration => range switch
        {
            TimeRange.OneHour => TimeSpan.FromHours(1),
            TimeRange.ThreeHours => TimeSpan.FromHours(3),
            TimeRange.SixHours => TimeSpan.FromHours(6),
            TimeRange.TwelveHours => TimeSpan.FromHours(12),
            TimeRange.OneDay => TimeSpan.FromDays(1),
            _ => null,
        };

        internal TextKey Text => range switch
        {
            TimeRange.OneHour => TextKey.TimeRangeOneHour,
            TimeRange.ThreeHours => TextKey.TimeRangeThreeHours,
            TimeRange.SixHours => TextKey.TimeRangeSixHours,
            TimeRange.TwelveHours => TextKey.TimeRangeTwelveHours,
            TimeRange.OneDay => TextKey.TimeRangeOneDay,
            _ => TextKey.TimeRangeAll,
        };

        #endregion
    }
}
