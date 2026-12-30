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
        IReadOnlyList<Preset> presets = [];

        try
        {
            using var stream = File.OpenRead(file);
            var content = PresetFormat.Read(stream);
            presets = content.Presets;
            IsFromNewerApp = content.IsFromNewerApp;
            IsComplete = content is { IsFromNewerApp: false, IsKnownFormat: true, Rejected.Count: 0 };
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
        return !_isProtected && SafeFile.TryWrite(file, PresetFormat.Write(presets));
    }

    /// <summary>True for every file beside the one with the presets, for example the settings of the app.</summary>
    internal bool IsInAppFolder(string path)
    {
        // Not every system has file names with capital letters, so this must rather be too strict.
        return string.Equals(
            Path.GetDirectoryName(Path.GetFullPath(path)),
            Path.GetDirectoryName(Path.GetFullPath(file)),
            StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
