using System.Text.Json.Serialization;

namespace Mc3000Recharged.App.Settings;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SettingsFile))]
internal sealed partial class SettingsFileContext : JsonSerializerContext;
