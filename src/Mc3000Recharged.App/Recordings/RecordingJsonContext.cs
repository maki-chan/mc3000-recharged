using System.Text.Json.Serialization;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Recordings;

/// <summary>For the parts of a recording that are stored as text, because nothing has to search in them.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SlotSettings))]
[JsonSerializable(typeof(IReadOnlyList<RecordedStep>))]
internal sealed partial class RecordingJsonContext : JsonSerializerContext;
