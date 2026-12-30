using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>The list of the presets, and the values of the selected one.</summary>
internal sealed partial class PresetsView : UserControl
{
    #region Constants

    private const string FileExtension = "json";

    #endregion

    #region Fields

    /// <summary>True while the user chooses a file. Not every system blocks the window behind that dialog.</summary>
    private bool _isChoosingFile;

    #endregion

    #region Constructors

    public PresetsView()
    {
        InitializeComponent();
        DeleteWarning.PropertyChanged += OnDeleteWarningChanged;
    }

    #endregion

    #region Private Methods

    /// <summary>A new preset needs another name first.</summary>
    private void OnNewClick(object? sender, RoutedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        });
    }

    private void OnDuplicateItemClick(object? sender, RoutedEventArgs e) => Duplicate((sender as Control)?.DataContext);

    private void OnDeleteItemClick(object? sender, RoutedEventArgs e) => RequestDelete((sender as Control)?.DataContext);

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e)
        {
            case { Key: Key.D, KeyModifiers: KeyModifiers.Control }:
                Duplicate(PresetList.SelectedItem);
                e.Handled = true;
                break;

            // The delete key of a Mac is the one that is called backspace elsewhere.
            case { Key: Key.Delete or Key.Back, KeyModifiers: KeyModifiers.None }:
                RequestDelete(PresetList.SelectedItem);
                e.Handled = true;
                break;
        }
    }

    private void OnImportClick(object? sender, RoutedEventArgs e) => ChooseFileAsync(ImportAsync).EndAppOnError();

    private void OnExportSelectedClick(object? sender, RoutedEventArgs e) => Export(isOnlySelected: true);

    private void OnExportAllClick(object? sender, RoutedEventArgs e) => Export(isOnlySelected: false);

    private void Export(bool isOnlySelected)
    {
        ExportButton.Flyout?.Hide();
        ChooseFileAsync((page, storage) => ExportAsync(page, storage, isOnlySelected)).EndAppOnError();
    }

    private async Task ChooseFileAsync(Func<PresetsViewModel, IStorageProvider, Task> action)
    {
        if (_isChoosingFile || DataContext is not PresetsViewModel page || TopLevel.GetTopLevel(this) is not { StorageProvider: var storage })
        {
            return;
        }

        _isChoosingFile = true;

        try
        {
            await action(page, storage);
        }
        finally
        {
            _isChoosingFile = false;
        }
    }

    private async Task ImportAsync(PresetsViewModel page, IStorageProvider storage)
    {
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = FindText(TextKey.ImportPresetsTitle),
            FileTypeFilter = [CreateFileType()],
        });

        if (files is [var file, ..])
        {
            await page.ImportAsync(file.Name, file.OpenReadAsync);
        }
    }

    private async Task ExportAsync(PresetsViewModel page, IStorageProvider storage, bool isOnlySelected)
    {
        var (presets, fileName) = page.PrepareExport(isOnlySelected);

        if (presets.Count == 0)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = FindText(TextKey.ExportPresets),
            SuggestedFileName = $"{fileName}.{FileExtension}",
            DefaultExtension = FileExtension,
            FileTypeChoices = [CreateFileType()],
            ShowOverwritePrompt = true,
        });

        if (file is not null)
        {
            await page.ExportAsync(presets, file.Name, file.TryGetLocalPath(), file.OpenWriteAsync);
        }
    }

    private FilePickerFileType CreateFileType()
    {
        return new FilePickerFileType(FindText(TextKey.PresetFiles))
        {
            Patterns = [$"*.{FileExtension}"],
            MimeTypes = ["application/json"],
            AppleUniformTypeIdentifiers = ["public.json"],
        };
    }

    private string FindText(TextKey key) => this.TryFindResource(Localizer.ResourcePrefix + key, out var text) && text is string known ? known : "";

    private void Duplicate(object? item)
    {
        if (DataContext is PresetsViewModel page && item is PresetEditor editor)
        {
            page.Duplicate(editor);
        }
    }

    private void RequestDelete(object? item)
    {
        if (DataContext is PresetsViewModel page && item is PresetEditor editor)
        {
            page.RequestDelete(editor);
        }
    }

    /// <summary>The question gets the focus, and the list gets it back after the answer.</summary>
    private void OnDeleteWarningChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
        {
            Dispatcher.UIThread.Post(MoveFocus);
        }
    }

    private void MoveFocus()
    {
        if (!IsEffectivelyVisible)
        {
            return;
        }

        if (DeleteWarning.IsVisible)
        {
            CancelDeleteButton.Focus();
        }
        else if (TopLevel.GetTopLevel(this)?.FocusManager.GetFocusedElement() is not Control { IsEffectivelyVisible: true } and not TopLevel
            && PresetList.SelectedItem is { } item)
        {
            PresetList.ContainerFromItem(item)?.Focus();
        }
    }

    #endregion
}
