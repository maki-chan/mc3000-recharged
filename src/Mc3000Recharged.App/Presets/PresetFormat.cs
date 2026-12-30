using System.Text.Json;

namespace Mc3000Recharged.App.Presets;

/// <summary>
/// The format of the files with presets. The own file of the app and exported files are the same, so that both are always checked in
/// the same way.
/// </summary>
internal static class PresetFormat
{
    #region Constants

    /// <summary>
    /// Has to be raised if an older app would misunderstand the file, for example because a value has another meaning or a new one is
    /// important for safety.
    /// </summary>
    internal const int CurrentVersion = 1;

    #endregion

    #region Internal Methods

    internal static string Write(IEnumerable<Preset> presets)
    {
        var context = PresetsFileContext.Default;
        var entries = presets.Select(preset => JsonSerializer.SerializeToElement(PresetEntry.Create(preset), context.PresetEntry));

        return JsonSerializer.Serialize(new PresetsFile(CurrentVersion, [.. entries]), context.PresetsFile);
    }

    /// <exception cref="JsonException">This is not a file with presets.</exception>
    internal static PresetContent Read(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, PresetsFileContext.Default.PresetsFile);

        // The values of a newer version could mean something else, which would be dangerous.
        if (file?.Version > CurrentVersion)
        {
            return new PresetContent([], []) { IsFromNewerApp = true };
        }

        var presets = new List<Preset>();
        var rejected = new List<RejectedPreset>();

        foreach (var entry in file?.Presets ?? [])
        {
            var preset = Read(entry);

            if (preset is { IsAllowed: true })
            {
                presets.Add(preset);
            }
            else
            {
                rejected.Add(new RejectedPreset(preset?.Name ?? FindName(entry), preset));
            }
        }

        return new PresetContent(presets, rejected) { IsKnownFormat = file is { Version: null or CurrentVersion, Presets: not null } };
    }

    #endregion

    #region Private Methods

    private static Preset? Read(JsonElement entry)
    {
        try
        {
            return entry.Deserialize(PresetsFileContext.Default.PresetEntry)?.ToPreset();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? FindName(JsonElement entry)
    {
        try
        {
            return entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                ? name.GetString()
                : null;
        }
        catch (InvalidOperationException)
        {
            // The text contains half a character.
            return null;
        }
    }

    #endregion
}
