using System.Text.Json;

namespace Mc3000Recharged.App.Presets;

/// <summary>The content of the file with the presets.</summary>
/// <param name="Version">Files without it have the format of version 1.</param>
/// <param name="Presets">Read one by one, so that a damaged preset does not make the others unreadable.</param>
internal sealed record PresetsFile(int? Version, IReadOnlyList<JsonElement>? Presets);
