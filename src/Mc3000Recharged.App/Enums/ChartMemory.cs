namespace Mc3000Recharged.App.Enums;

/// <summary>The most memory for the readings of all slots together. The names are stored in the settings.</summary>
internal enum ChartMemory
{
    SixteenthGigabyte,
    EighthGigabyte,
    QuarterGigabyte,
    HalfGigabyte,
    OneGigabyte,
    TwoGigabytes,
    FourGigabytes,
    EightGigabytes,
}

/// <summary>Size and name of the limits.</summary>
internal static class ChartMemoryExtensions
{
    #region Constants

    private const long Gigabyte = 1L << 30;

    #endregion

    extension(ChartMemory memory)
    {
        #region Properties

        internal long Bytes => memory switch
        {
            ChartMemory.SixteenthGigabyte => Gigabyte / 16,
            ChartMemory.EighthGigabyte => Gigabyte / 8,
            ChartMemory.QuarterGigabyte => Gigabyte / 4,
            ChartMemory.HalfGigabyte => Gigabyte / 2,
            ChartMemory.TwoGigabytes => 2 * Gigabyte,
            ChartMemory.FourGigabytes => 4 * Gigabyte,
            ChartMemory.EightGigabytes => 8 * Gigabyte,
            _ => Gigabyte,
        };

        /// <summary>The same in every language.</summary>
        internal string Name => memory switch
        {
            ChartMemory.SixteenthGigabyte => "64 MB",
            ChartMemory.EighthGigabyte => "128 MB",
            ChartMemory.QuarterGigabyte => "256 MB",
            ChartMemory.HalfGigabyte => "512 MB",
            ChartMemory.TwoGigabytes => "2 GB",
            ChartMemory.FourGigabytes => "4 GB",
            ChartMemory.EightGigabytes => "8 GB",
            _ => "1 GB",
        };

        #endregion
    }
}
