using Avalonia.Platform.Storage;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>A file that was chosen in a <see cref="TestStorage"/>.</summary>
internal sealed class TestStorageFile(string path) : IStorageFile
{
    #region Properties

    public string Name => System.IO.Path.GetFileName(path);

    public Uri Path => new(path);

    public bool CanBookmark => false;

    #endregion

    #region Public Methods

    public void Dispose()
    {
        // Nothing is open.
    }

    public Task<Stream> OpenReadAsync() => Task.FromResult<Stream>(File.OpenRead(path));

    /// <summary>Does not make an existing file empty, because the app must not rely on it.</summary>
    public Task<Stream> OpenWriteAsync() => Task.FromResult<Stream>(File.OpenWrite(path));

    public Task<StorageItemProperties> GetBasicPropertiesAsync() => throw new NotSupportedException();

    public Task<string?> SaveBookmarkAsync() => throw new NotSupportedException();

    public Task<IStorageFolder?> GetParentAsync() => throw new NotSupportedException();

    public Task DeleteAsync() => throw new NotSupportedException();

    public Task<IStorageItem?> MoveAsync(IStorageFolder destination) => throw new NotSupportedException();

    #endregion
}
