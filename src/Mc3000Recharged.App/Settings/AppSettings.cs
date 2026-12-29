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

    /// <summary>What the large chart of one slot shows.</summary>
    internal Quantity Quantities { get; init; } = Quantity.All;

    /// <summary>What the chart of several slots shows. With all quantities, there would be up to 16 curves.</summary>
    internal Quantity OverviewQuantities { get; init; } = Quantity.Voltage;

    internal ChartMemory ChartMemory { get; init; } = ChartMemory.OneGigabyte;

    #endregion
}
