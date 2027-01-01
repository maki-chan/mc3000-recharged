namespace Mc3000Recharged.App.ViewModels;

/// <summary>One step of the selected recording as text.</summary>
/// <param name="Name">What the slot was doing, and in which cycle.</param>
/// <param name="Duration">How long it has taken.</param>
/// <param name="Capacity">Null if nothing was charged or discharged.</param>
internal sealed record RecordingStepRow(string Name, string Duration, string? Capacity);
