using System.Text.Json;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// The dialog that shows what a file with presets contains, before anything is imported. Nothing is replaced unless the user has chosen it.
/// </summary>
internal sealed class PresetImportViewModel : ObservableObject
{
    #region Constants

    /// <summary>More than a thousand presets. Larger files are something else and could use up the memory.</summary>
    internal const int MaximumFileSize = 1024 * 1024;

    #endregion

    #region Fields

    private readonly PresetService _presets;
    private readonly Localizer _localizer;
    private readonly Func<Preset, bool> _hasUnsavedChanges;
    private readonly Action<int> _imported;

    /// <summary>Why nothing of the file can be used. Null if there is something to show.</summary>
    private TextKey? _error;

    #endregion

    #region Properties

    public bool IsOpen { get; private set; }

    public string FileName { get; private set; } = "";

    public string? Error => _error is { } key ? _localizer[key] : null;

    public IReadOnlyList<PresetImportItem> Items { get; private set; } = [];

    public IReadOnlyList<RejectedPresetItem> Rejected { get; private set; } = [];

    public bool HasItems => Items.Count > 0;

    public bool HasRejected => Rejected.Count > 0;

    public bool CanImport => IsOpen && Selection.Count > 0;

    public string ImportText => _localizer.Format(TextKey.ImportCount, _localizer.CountPresets(Selection.Count));

    /// <summary>There is nothing to cancel if nothing can be imported.</summary>
    public string CloseText => _localizer[HasItems ? TextKey.Cancel : TextKey.Close];

    public Command ImportCommand { get; }

    public Command CloseCommand { get; }

    private IReadOnlyList<PresetImportItem> Selection => [.. Items.Where(item => item.IsSelected)];

    #endregion

    #region Constructors

    /// <param name="presets">Gets the imported presets.</param>
    /// <param name="localizer">Supplies the texts.</param>
    /// <param name="hasUnsavedChanges">Returns whether the user is just changing a preset.</param>
    /// <param name="imported">Called with the number of presets after they were imported.</param>
    internal PresetImportViewModel(PresetService presets, Localizer localizer, Func<Preset, bool> hasUnsavedChanges, Action<int> imported)
    {
        _presets = presets;
        _localizer = localizer;
        _hasUnsavedChanges = hasUnsavedChanges;
        _imported = imported;
        ImportCommand = new Command(Import);
        CloseCommand = new Command(Close);
        localizer.LanguageChanged += (_, _) => Refresh();
    }

    #endregion

    #region Internal Methods

    /// <summary>Reads the file and shows what is in it, or why it cannot be used.</summary>
    /// <param name="fileName">Shown to the user.</param>
    /// <param name="open">Opens the file.</param>
    internal async Task OpenAsync(string fileName, Func<Task<Stream>> open)
    {
        PresetContent? content = null;
        TextKey? error = null;

        try
        {
            await using var stream = await open();
            content = await ReadAsync(stream);
        }
        catch (JsonException)
        {
            error = TextKey.ImportNoPresets;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = TextKey.ImportNotReadable;
        }

        Show(fileName, content, error);
    }

    #endregion

    #region Private Methods

    private static async Task<PresetContent> ReadAsync(Stream stream)
    {
        // The size is not always known before.
        using var content = new MemoryStream();
        var buffer = new byte[81920];

        while (await stream.ReadAsync(buffer) is > 0 and var count)
        {
            await content.WriteAsync(buffer.AsMemory(0, count));

            if (content.Length > MaximumFileSize)
            {
                throw new JsonException("The file is too large.");
            }
        }

        content.Position = 0;

        return PresetFormat.Read(content);
    }

    private static TextKey? FindError(PresetContent content)
    {
        if (content.IsFromNewerApp)
        {
            return TextKey.ImportNewerApp;
        }

        return content.IsKnownFormat && content.Presets.Count + content.Rejected.Count > 0 ? null : TextKey.ImportNoPresets;
    }

    private void Show(string fileName, PresetContent? content, TextKey? error)
    {
        _error = error ?? (content is null ? TextKey.ImportNoPresets : FindError(content));
        var isUsable = _error is null && content is not null;
        FileName = fileName;
        Items = isUsable ? CreateItems(content!.Presets) : [];
        Rejected = isUsable ? [.. content!.Rejected.Select(preset => new RejectedPresetItem(preset, _localizer))] : [];
        IsOpen = true;
        Refresh();
    }

    private IReadOnlyList<PresetImportItem> CreateItems(IReadOnlyList<Preset> presets)
    {
        var items = new List<PresetImportItem>();

        foreach (var preset in presets)
        {
            var existing = _presets.Find(preset.Name);
            var isKnown = items.Select(item => item.Preset).Append(existing).OfType<Preset>().Any(other => IsSame(other, preset));

            // Only one preset of the file can replace the existing one. Otherwise, the others would get lost.
            var canReplace = existing is not null && !items.Any(item => HasSameName(item.Preset, preset));
            items.Add(new PresetImportItem(
                preset,
                canReplace ? existing : null,
                isKnown,
                existing is not null && _hasUnsavedChanges(existing),
                _localizer,
                Refresh));
        }

        return items;
    }

    private static bool HasSameName(Preset first, Preset second) => string.Equals(first.Name, second.Name, StringComparison.OrdinalIgnoreCase);

    private static bool IsSame(Preset first, Preset second)
    {
        return HasSameName(first, second) && first.NominalCapacityMah == second.NominalCapacityMah && first.Matches(second.Settings);
    }

    /// <summary>
    /// The name of each preset depends on all others. Those that can keep theirs come first, so that a preset "A (2)" from the file does
    /// not lose its name to the copy of another one.
    /// </summary>
    private void Refresh()
    {
        var names = new Dictionary<PresetImportItem, string>();

        foreach (var item in Items.Where(item => item.IsSelected).OrderBy(item => item.Replaced is null).ThenBy(item => _presets.Find(item.Name) is not null))
        {
            names.Add(item, item.Replaced is null ? _presets.CreateName(item.Name, names.Values) : item.Name);
        }

        foreach (var item in Items)
        {
            item.Refresh(names.GetValueOrDefault(item, item.Name));
        }

        foreach (var item in Rejected)
        {
            item.Refresh();
        }

        RaiseAllChanged();
    }

    private void Import()
    {
        if (!CanImport)
        {
            return;
        }

        var selection = Selection;
        Close();
        _presets.Import([.. selection.Select(item => (item.Preset with { Name = item.NewName }, item.Replaced))]);
        _imported(selection.Count);
    }

    private void Close()
    {
        IsOpen = false;
        RaiseAllChanged();
    }

    #endregion
}
