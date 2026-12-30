namespace Mc3000Recharged.App.Presets;

/// <summary>A preset from a file that the app does not use.</summary>
/// <param name="Name">Null if it is missing.</param>
/// <param name="Preset">The values, of which at least one is not allowed. Null if they could not be read completely.</param>
internal sealed record RejectedPreset(string? Name, Preset? Preset);
