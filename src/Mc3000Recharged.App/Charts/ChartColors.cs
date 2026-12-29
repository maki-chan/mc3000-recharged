using Mc3000Recharged.App.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>The colors of a chart in the current theme.</summary>
/// <param name="Text">For names and units.</param>
/// <param name="MutedText">For the labels of the axes.</param>
/// <param name="Grid">For the lines behind the curves.</param>
/// <param name="Background">For the area behind names that are in front of a curve.</param>
/// <param name="Quantities">For the curve and the axis of each quantity if a field only has the curves of one slot.</param>
/// <param name="Slots">For all curves of each slot if a field can have those of several, by its zero-based index.</param>
internal sealed record ChartColors(
    SKColor Text,
    SKColor MutedText,
    SKColor Grid,
    SKColor Background,
    IReadOnlyDictionary<Quantity, SKColor> Quantities,
    IReadOnlyList<SKColor> Slots);
