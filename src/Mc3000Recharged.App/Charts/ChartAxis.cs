using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>A vertical axis at one of the fields of a chart.</summary>
/// <param name="Quantity">The quantity of the axis.</param>
/// <param name="Row">The index of the field, from top to bottom.</param>
internal readonly record struct ChartAxis(Quantity Quantity, int Row);
