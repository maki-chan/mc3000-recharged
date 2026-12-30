using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Platform.Storage;

namespace Mc3000Recharged.App.Tests.Support;

/// <summary>Replaces the file dialogs of the system. The "user" always chooses the same file.</summary>
internal sealed class TestStorage : IStorageProviderFactory, IStorageProvider
{
    #region Properties

    public bool CanOpen => true;

    public bool CanSave => true;

    public bool CanPickFolder => false;

    /// <summary>The file that the user chooses. Null to cancel the dialog.</summary>
    internal string? Choice { get; set; }

    /// <summary>What the app wanted from the last dialog that saves a file.</summary>
    internal FilePickerSaveOptions? SaveOptions { get; private set; }

    #endregion

    #region Public Methods

    public IStorageProvider CreateProvider(TopLevel topLevel) => this;

    public Task<IReadOnlyList<IStorageFile>> OpenFilePickerAsync(FilePickerOpenOptions options)
    {
        return Task.FromResult<IReadOnlyList<IStorageFile>>(Choice is { } path ? [new TestStorageFile(path)] : []);
    }

    public Task<IStorageFile?> SaveFilePickerAsync(FilePickerSaveOptions options)
    {
        SaveOptions = options;

        return Task.FromResult<IStorageFile?>(Choice is { } path ? new TestStorageFile(path) : null);
    }

    public Task<OpenFilePickerResult> OpenFilePickerWithResultAsync(FilePickerOpenOptions options) => throw new NotSupportedException();

    public Task<SaveFilePickerResult> SaveFilePickerWithResultAsync(FilePickerSaveOptions options) => throw new NotSupportedException();

    public Task<IReadOnlyList<IStorageFolder>> OpenFolderPickerAsync(FolderPickerOpenOptions options) => throw new NotSupportedException();

    public Task<IStorageBookmarkFile?> OpenFileBookmarkAsync(string bookmark) => throw new NotSupportedException();

    public Task<IStorageBookmarkFolder?> OpenFolderBookmarkAsync(string bookmark) => throw new NotSupportedException();

    public Task<IStorageFile?> TryGetFileFromPathAsync(Uri filePath) => throw new NotSupportedException();

    public Task<IStorageFolder?> TryGetFolderFromPathAsync(Uri folderPath) => throw new NotSupportedException();

    public Task<IStorageFolder?> TryGetWellKnownFolderAsync(WellKnownFolder wellKnownFolder) => throw new NotSupportedException();

    #endregion
}
