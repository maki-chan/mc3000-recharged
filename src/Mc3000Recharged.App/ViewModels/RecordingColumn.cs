namespace Mc3000Recharged.App.ViewModels;

/// <summary>The head of a column in the comparison of recordings.</summary>
/// <param name="Name">The same name as in the chart, but with a line for each of its parts.</param>
/// <param name="ChartIndex">Decides about the color.</param>
internal sealed record RecordingColumn(string Name, int ChartIndex);
