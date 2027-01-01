namespace Mc3000Recharged.App.TestSupport;

/// <summary>A new folder for one test, so that no test touches the settings of the user.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    #region Fields

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("mc3000-recharged-tests-");

    #endregion

    #region Properties

    internal string SettingsFile => Path.Combine(_folder.FullName, "settings", "settings.json");

    internal string PresetsFile => Path.Combine(_folder.FullName, "settings", "presets.json");

    /// <summary>In a folder of its own, like on every system except macOS.</summary>
    internal string RecordingsFile => Path.Combine(_folder.FullName, "recordings", "recordings.db");

    internal string LockFile => Path.Combine(_folder.FullName, "settings", "app.lock");

    /// <summary>A file outside of the folder of the app, for exports and imports.</summary>
    internal string ExchangeFile => Path.Combine(_folder.FullName, "exchange.json");

    /// <summary>The names of all files that the test has created.</summary>
    internal IReadOnlyList<string> FileNames => [.. _folder.EnumerateFiles("*", SearchOption.AllDirectories).Select(file => file.Name).Order()];

    #endregion

    #region Public Methods

    public void Dispose() => _folder.Delete(recursive: true);

    #endregion

    #region Internal Methods

    internal void WriteSettings(string content)
    {
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "settings"));
        File.WriteAllText(SettingsFile, content);
    }

    internal void WritePresets(string content)
    {
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "settings"));
        File.WriteAllText(PresetsFile, content);
    }

    #endregion
}
