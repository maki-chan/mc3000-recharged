using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Settings;

/// <summary>What one of the large charts shows, and how.</summary>
/// <param name="Quantities">The visible quantities.</param>
/// <param name="Layout">How they are arranged.</param>
internal sealed record ChartOptions(Quantity Quantities, ChartLayout Layout);
