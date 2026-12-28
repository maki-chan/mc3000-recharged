namespace Mc3000Recharged.App.ViewModels;

/// <summary>A value and all selected slots that have it.</summary>
/// <param name="SlotNumbers">The numbers of the slots, starting with 1.</param>
/// <param name="Text">The value with its unit.</param>
/// <param name="Description">The slots and the value as one text, for screen readers.</param>
internal sealed record ValueGroup(IReadOnlyList<string> SlotNumbers, string Text, string Description);
