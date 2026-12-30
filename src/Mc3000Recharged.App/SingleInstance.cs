using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App;

/// <summary>
/// Makes sure that the user has the app open only once, because two windows would control the same charger and overwrite each other's
/// files. The system releases the locked file when the process ends, even after a crash.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    #region Constants

    private const string FileName = "app.lock";

    /// <summary>The error for a file that is locked by someone else.</summary>
    private const int WindowsSharingViolation = unchecked((int)0x80070020);

    private const int LinuxWouldBlock = 11;
    private const int MacWouldBlock = 35;

    #endregion

    #region Fields

    /// <summary>
    /// An app that was just closed needs a moment to end, and a virus scanner may have the file open. Nobody notices this delay.
    /// </summary>
    internal static readonly TimeSpan DefaultPatience = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(100);

    private readonly FileStream? _lock;

    #endregion

    #region Properties

    internal static string DefaultFile => Path.Combine(SettingsStore.DefaultFolder, FileName);

    /// <summary>False if the app is already open. Then, this process must not touch the charger or the files of the user.</summary>
    internal bool IsFirst { get; }

    #endregion

    #region Constructors

    private SingleInstance(FileStream? file, bool isFirst)
    {
        _lock = file;
        IsFirst = isFirst;
    }

    #endregion

    #region Public Methods

    public void Dispose() => _lock?.Dispose();

    #endregion

    #region Internal Methods

    /// <param name="file">Stays empty, and is never deleted, because another process could lock it at the same moment.</param>
    /// <param name="patience">How long to wait for the lock.</param>
    internal static SingleInstance Start(string file, TimeSpan patience)
    {
        var end = DateTime.UtcNow + patience;

        while (true)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file) ?? "");

                return new SingleInstance(new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), isFirst: true);
            }
            catch (IOException exception) when (IsLocked(exception))
            {
                if (DateTime.UtcNow >= end)
                {
                    return new SingleInstance(null, isFirst: false);
                }

                Thread.Sleep(RetryInterval);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Without a writable folder, nobody could ever open the app if this was treated like a lock.
                return new SingleInstance(null, isFirst: true);
            }
        }
    }

    #endregion

    #region Private Methods

    private static bool IsLocked(IOException exception)
    {
        if (OperatingSystem.IsWindows())
        {
            return exception.HResult == WindowsSharingViolation;
        }

        return exception.HResult == (OperatingSystem.IsMacOS() ? MacWouldBlock : LinuxWouldBlock);
    }

    #endregion
}
