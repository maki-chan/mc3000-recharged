using System.Globalization;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>The language of a chart.</summary>
/// <param name="Culture">Decides on the format of numbers.</param>
/// <param name="Names">The name of each quantity.</param>
/// <param name="SlotNames">The name of each slot, by its zero-based index.</param>
/// <param name="ThinnedOut">Explains why there are ranges instead of single values, with a placeholder for their duration.</param>
internal sealed record ChartTexts(
    CultureInfo Culture, IReadOnlyDictionary<Quantity, string> Names, IReadOnlyList<string> SlotNames, string ThinnedOut);
