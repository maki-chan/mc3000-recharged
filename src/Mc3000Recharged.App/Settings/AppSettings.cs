using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Settings;

/// <summary>The settings of the app itself, not those of the charger. The defaults apply to the first start.</summary>
internal sealed record AppSettings
{
    #region Properties

    internal AppLanguage Language { get; init; } = AppLanguage.English;

    internal AppTheme Theme { get; init; } = AppTheme.System;

    internal PollingRate PollingRate { get; init; } = PollingRate.Standard;

    internal TimeRange TimeRange { get; init; } = TimeRange.ThreeHours;

    /// <summary>For the chart of one slot.</summary>
    internal ChartOptions SlotChart { get; init; } = new(Quantity.All, ChartLayout.Mixed);

    /// <summary>For the chart of several slots. With all quantities, there would be up to 16 curves.</summary>
    internal ChartOptions OverviewChart { get; init; } = new(Quantity.Voltage, ChartLayout.Mixed);

    /// <summary>For the chart of one recording.</summary>
    internal ChartOptions RecordingChart { get; init; } = new(Quantity.All, ChartLayout.Mixed);

    /// <summary>For the chart of several recordings.</summary>
    internal ChartOptions ComparisonChart { get; init; } = new(Quantity.Voltage, ChartLayout.Mixed);

    internal ChartMemory ChartMemory { get; init; } = ChartMemory.OneGigabyte;

    #endregion
}
