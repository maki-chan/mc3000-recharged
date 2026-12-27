namespace Mc3000Recharged.App.Tests.Support;

/// <summary>A new folder for one test, so that no test touches the settings of the user.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    #region Fields

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("mc3000-recharged-tests-");

    #endregion

    #region Properties

    internal string SettingsFile => Path.Combine(_folder.FullName, "settings", "settings.json");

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

    #endregion
}
