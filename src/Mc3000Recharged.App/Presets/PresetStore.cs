using System.Text.Json;
using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App.Presets;

/// <summary>
/// Reads and writes the file with the presets. It is not the one with the settings of the app, so resetting them cannot delete the
/// presets.
/// </summary>
internal sealed class PresetStore(string file)
{
    #region Constants

    /// <summary>
    /// Has to be raised if an older app would misunderstand the file, for example because a value has another meaning or a new one is
    /// important for safety.
    /// </summary>
    internal const int CurrentVersion = 1;

    private const string FileName = "presets.json";

    #endregion

    #region Fields

    /// <summary>True if there is a file whose content would be lost if it was replaced.</summary>
    private bool _isProtected;

    #endregion

    #region Properties

    internal static string DefaultFile => Path.Combine(SettingsStore.DefaultFolder, FileName);

    /// <summary>False if the file has presets that cannot be read. Then, there is a copy of it, unless it is from a newer app.</summary>
    internal bool IsComplete { get; private set; } = true;

    /// <summary>True if a newer version of the app has written the file. Then, it is neither used nor changed.</summary>
    internal bool IsFromNewerApp { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>Returns all presets that can be read and that the charger allows.</summary>
    internal IReadOnlyList<Preset> Load()
    {
        var presets = new List<Preset>();

        try
        {
            using var stream = File.OpenRead(file);
            var content = JsonSerializer.Deserialize(stream, PresetsFileContext.Default.PresetsFile);
            IsFromNewerApp = content?.Version > CurrentVersion;
            IsComplete = !IsFromNewerApp && content is { Version: null or CurrentVersion, Presets: not null };

            // The values of an unknown version could mean something else, which would be dangerous.
            foreach (var entry in IsFromNewerApp ? [] : content?.Presets ?? [])
            {
                if (Read(entry) is { } preset)
                {
                    presets.Add(preset);
                }
                else
                {
                    IsComplete = false;
                }
            }
        }
        catch (JsonException)
        {
            IsComplete = false;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            // There is no file before the first preset is saved.
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            IsComplete = false;
        }

        _isProtected = IsFromNewerApp || (!IsComplete && !SafeFile.TryKeepDamaged(file));

        return presets;
    }

    /// <summary>Returns false if the file cannot be written, or if this would destroy presets that could not be read.</summary>
    internal bool TrySave(IReadOnlyList<Preset> presets)
    {
        if (_isProtected)
        {
            return false;
        }

        var context = PresetsFileContext.Default;
        var entries = presets.Select(preset => JsonSerializer.SerializeToElement(PresetEntry.Create(preset), context.PresetEntry));

        return SafeFile.TryWrite(file, JsonSerializer.Serialize(new PresetsFile(CurrentVersion, [.. entries]), context.PresetsFile));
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

    #endregion
}
