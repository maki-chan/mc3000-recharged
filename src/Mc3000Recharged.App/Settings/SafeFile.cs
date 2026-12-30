namespace Mc3000Recharged.App.Settings;

/// <summary>Writes the files of the user in a way that never loses the old content.</summary>
internal static class SafeFile
{
    #region Constants

    private const string TemporarySuffix = ".new";
    private const string DamagedSuffix = ".damaged";

    #endregion

    #region Internal Methods

    /// <summary>Returns false if the file cannot be written.</summary>
    internal static bool TryWrite(string file, string content)
    {
        try
        {
            if (Path.GetDirectoryName(file) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            // Replaced in one step, so that a crash cannot leave half a file.
            File.WriteAllText(file + TemporarySuffix, content);
            File.Move(file + TemporarySuffix, file, overwrite: true);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Keeps a copy of a file that cannot be read completely. Returns false if this is not possible.</summary>
    internal static bool TryKeepDamaged(string file)
    {
        try
        {
            File.Copy(file, file + DamagedSuffix, overwrite: true);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    #endregion
}
