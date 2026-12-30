using System.Text.Json.Serialization;

namespace Mc3000Recharged.App.Presets;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(PresetsFile))]
[JsonSerializable(typeof(PresetEntry))]
internal sealed partial class PresetsFileContext : JsonSerializerContext;
