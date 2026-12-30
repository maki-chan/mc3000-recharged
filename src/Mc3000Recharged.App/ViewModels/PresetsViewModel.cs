using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The page with the presets. Only the dialog for the slots can change something in the charger.</summary>
internal sealed class PresetsViewModel : ObservableObject
{
    #region Constants

    private const string AllPresetsFileName = "MC3000 presets";
    private const string FileNamePrefix = "MC3000 ";

    /// <summary>Not allowed in the file names of at least one system.</summary>
    private const string SpecialCharacters = "<>:\"/\\|?*";

    #endregion

    #region Fields

    private readonly PresetService _presets;
    private readonly Localizer _localizer;
    private readonly IReadOnlyList<SlotViewModel> _slots;
    private readonly PresetTracker _tracker;
    private readonly List<PresetEditor> _editors = [];

    /// <summary>True for a moment while the items of the list are replaced.</summary>
    private bool _isSelectionHidden;

    private bool _isDeleteRequested;

    /// <summary>Returns the result of the last import or export in the current language.</summary>
    private Func<string>? _transferText;

    #endregion

    #region Properties

    /// <summary>The presets that contain the text of the filter. New ones come first, and all others are sorted by name.</summary>
    public ObservableCollection<PresetEditor> Items { get; } = [];

    /// <summary>Only presets with this text in their name are in the list.</summary>
    public string Filter
    {
        get;
        set
        {
            // A text box can report null for an empty text.
            field = (string?)value ?? "";
            Refresh();
        }
    } = "";

    /// <summary>The preset on the right side. It stays there if the filter removes it from the list.</summary>
    public PresetEditor? Selected { get; private set; }

    /// <summary>The selection of the list, which is empty if the selected preset is not in it.</summary>
    public PresetEditor? SelectedItem
    {
        get => !_isSelectionHidden && Selected is { } editor && Items.Contains(editor) ? editor : null;
        set
        {
            // Null only means that the list has changed.
            if (value is not null)
            {
                Select(value);
            }
        }
    }

    public bool HasSelection => Selected is not null;

    public bool IsNothingSelected => !HasSelection && !IsEmpty;

    public bool IsEmpty => _editors.Count == 0;

    /// <summary>Why the list is empty. Null if it is not.</summary>
    public string? EmptyText
    {
        get
        {
            if (IsEmpty)
            {
                return _localizer[TextKey.NoPresets];
            }

            return Items.Count == 0 ? _localizer.Format(TextKey.NoPresetFound, Filter.Trim()) : null;
        }
    }

    /// <summary>Why presets from the file are missing. Null if all could be read.</summary>
    public string? FileWarning => _presets.IsComplete
        ? null
        : _localizer[_presets.IsFromNewerApp ? TextKey.PresetsFromNewerApp : TextKey.PresetsUnreadable];

    /// <summary>The slots that have exactly the settings of the saved preset.</summary>
    public string UsedText => Selected?.Original is { } preset && _tracker.FindSlots(preset) is { Count: > 0 } slots
        ? _localizer.Format(TextKey.PresetUsed, _localizer.NameSlots(slots))
        : _localizer[TextKey.PresetNotUsed];

    public bool CanSave => Selected is { HasChanges: true, IsValid: true };

    /// <summary>A new preset can always be discarded.</summary>
    public bool CanDiscard => Selected is { HasChanges: true };

    public bool CanDuplicate => Selected is { CanDuplicate: true };

    public bool CanDelete => Selected is { CanDelete: true };

    /// <summary>Only a saved preset can be written, so that the slots never have settings that nobody can find again.</summary>
    public bool CanUse => Selected is { HasChanges: false };

    public string? UseExplanation => Selected is null || CanUse ? null : _localizer[TextKey.SavePresetFirst];

    public string StateText => _localizer[Selected is { HasChanges: true } ? TextKey.PresetHasChanges : TextKey.SavingChangesNoSlot];

    /// <summary>True while the user has to confirm that the preset is deleted.</summary>
    public bool IsDeleteWarningVisible => _isDeleteRequested && CanDelete;

    public string DeleteQuestion => _localizer.Format(TextKey.DeletePresetQuestion, Selected?.Title ?? "");

    /// <summary>The dialog that writes the selected preset to slots.</summary>
    public PresetSlotsViewModel SlotsDialog { get; }

    /// <summary>The dialog that shows the content of a file before it is imported.</summary>
    public PresetImportViewModel ImportDialog { get; }

    /// <summary>Only saved presets can be exported.</summary>
    public bool CanExport => _presets.Presets.Count > 0;

    public bool CanExportSelected => CanUse;

    /// <summary>The preset that would be exported, or why none can be.</summary>
    public string ExportSelectedText => Selected switch
    {
        null => _localizer[TextKey.NoPresetSelected],
        { HasChanges: true } => _localizer[TextKey.SavePresetFirst],
        { Title: var title } => title,
    };

    public string ExportAllText => _editors.Any(editor => editor.HasChanges)
        ? $"{_localizer.CountPresets(_presets.Presets.Count)}. {_localizer[TextKey.ExportWithoutChanges]}"
        : _localizer.CountPresets(_presets.Presets.Count);

    /// <summary>The result of the last import or export. Null if there was none yet, or if it is no longer interesting.</summary>
    public string? TransferText => _transferText?.Invoke();

    public bool HasTransferFailed { get; private set; }

    public Command NewCommand { get; }

    public Command DuplicateCommand { get; }

    public Command RequestDeleteCommand { get; }

    public Command CancelDeleteCommand { get; }

    public Command DeleteCommand { get; }

    public Command SaveCommand { get; }

    public Command DiscardCommand { get; }

    public Command UseCommand { get; }

    /// <summary>The unit of the charger. Null if it was not connected yet.</summary>
    private TemperatureUnit? ChargerUnit => _slots.Select(slot => slot.Program?.Unit).FirstOrDefault(unit => unit is { } known && Enum.IsDefined(known));

    #endregion

    #region Constructors

    internal PresetsViewModel(PresetService presets, Localizer localizer, ChargerMonitor monitor, MonitorViewModel overview)
    {
        _presets = presets;
        _localizer = localizer;
        _slots = overview.Slots;
        _tracker = overview.PresetTracker;
        SlotsDialog = new PresetSlotsViewModel(monitor, localizer, overview);
        ImportDialog = new PresetImportViewModel(
            presets, localizer, preset => _editors.Any(editor => editor.Original == preset && editor.HasChanges), OnImported);
        NewCommand = new Command(() => AddNew(
            new Preset(presets.CreateName(localizer[TextKey.NewPreset]), 0, PresetDefaults.Create(ChargerUnit ?? TemperatureUnit.Celsius))));
        DuplicateCommand = new Command(() => Duplicate(Selected));
        RequestDeleteCommand = new Command(() => RequestDelete(Selected));
        CancelDeleteCommand = new Command(() => ShowDeleteWarning(false));
        DeleteCommand = new Command(Delete);
        SaveCommand = new Command(() => Selected?.Save());
        DiscardCommand = new Command(Discard);
        UseCommand = new Command(Use);

        OnPresetsChanged();
        presets.Changed += (_, _) => OnPresetsChanged();
        localizer.LanguageChanged += (_, _) =>
        {
            _editors.ForEach(editor => editor.ForgetInputs());
            Refresh();
        };
        _tracker.Changed += (_, _) => RaiseChanged(nameof(UsedText));

        // Each reading contains the unit, but it hardly ever changes.
        monitor.ReadingReceived += (_, _) => UpdateUnit();
    }

    #endregion

    #region Internal Methods

    /// <summary>Creates a new preset with the same values, and shows it.</summary>
    internal void Duplicate(PresetEditor? editor)
    {
        if (editor is { CanDuplicate: true } && editor.CreatePreset() is var preset)
        {
            AddNew(preset with { Name = _presets.CreateName(preset.Name) });
        }
    }

    /// <summary>Shows the preset and asks whether it should be deleted.</summary>
    internal void RequestDelete(PresetEditor? editor)
    {
        if (editor is { CanDelete: true })
        {
            Select(editor);
            ShowDeleteWarning(true);
        }
    }

    /// <summary>Shows what is in the file. Nothing is imported before the user confirms it.</summary>
    /// <param name="fileName">Shown to the user.</param>
    /// <param name="open">Opens the file for reading.</param>
    internal Task ImportAsync(string fileName, Func<Task<Stream>> open)
    {
        ShowTransfer(null);

        return ImportDialog.OpenAsync(fileName, open);
    }

    /// <summary>Returns the saved presets for a file, and a name for it.</summary>
    internal (IReadOnlyList<Preset> Presets, string FileName) PrepareExport(bool isOnlySelected)
    {
        ShowTransfer(null);

        if (!isOnlySelected)
        {
            return (_presets.Sort(_localizer.Culture), AllPresetsFileName);
        }

        return CanExportSelected && Selected?.Original is { } preset
            ? ([preset], FileNamePrefix + string.Concat(preset.Name.Select(character => SpecialCharacters.Contains(character) ? '-' : character)))
            : ([], "");
    }

    /// <summary>Writes the presets into the file that the user has chosen, and shows whether this worked.</summary>
    /// <param name="presets">The presets from <see cref="PrepareExport"/>.</param>
    /// <param name="fileName">Shown to the user.</param>
    /// <param name="path">Null if the file is not on this computer.</param>
    /// <param name="open">Opens the file for writing.</param>
    internal async Task ExportAsync(IReadOnlyList<Preset> presets, string fileName, string? path, Func<Task<Stream>> open)
    {
        if (path is not null && _presets.IsInAppFolder(path))
        {
            ShowTransfer(() => _localizer[TextKey.ExportToAppFolder], hasFailed: true);

            return;
        }

        try
        {
            await using var stream = await open();

            // An older file could be longer.
            if (stream.CanSeek)
            {
                stream.SetLength(0);
            }

            await stream.WriteAsync(Encoding.UTF8.GetBytes(PresetFormat.Write(presets)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowTransfer(() => _localizer.Format(TextKey.ExportFailed, fileName), hasFailed: true);

            return;
        }

        ShowTransfer(() => _localizer.Format(TextKey.Exported, _localizer.CountPresets(presets.Count), fileName));
    }

    #endregion

    #region Private Methods

    private void ShowTransfer(Func<string>? text, bool hasFailed = false)
    {
        _transferText = text;
        HasTransferFailed = hasFailed;
        RaiseAllChanged();
    }

    private void OnImported(int count)
    {
        // Otherwise, the new presets could be invisible.
        Filter = "";
        ShowTransfer(() => _localizer.Format(TextKey.Imported, _localizer.CountPresets(count)));
    }

    /// <summary>Uses the unit of the charger, or the one of the preset if there is no charger.</summary>
    private PresetEditor CreateEditor(Preset? original, Preset content)
    {
        return new PresetEditor(original, content, ChargerUnit ?? content.Settings.TemperatureUnit, _presets, _localizer, Refresh);
    }

    private void UpdateUnit()
    {
        if (ChargerUnit is not { } unit)
        {
            return;
        }

        foreach (var editor in _editors)
        {
            editor.ChangeUnit(unit);
        }
    }

    /// <summary>Presets can also be saved in the sidebar of the monitor, or imported.</summary>
    private void OnPresetsChanged()
    {
        _editors.RemoveAll(editor => editor.Original is { } preset && !_presets.Presets.Contains(preset));

        foreach (var preset in _presets.Presets.Where(preset => _editors.All(editor => editor.Original != preset)).ToArray())
        {
            _editors.Add(CreateEditor(preset, preset));
        }

        // An import can replace the selected preset.
        if (Selected is { } old && !_editors.Contains(old))
        {
            Selected = _editors.Find(editor => string.Equals(editor.Title, old.Title, StringComparison.OrdinalIgnoreCase));
            _isDeleteRequested = false;
        }

        // Whether a name can be used depends on all saved presets, also on the old version of a preset that is just being saved.
        _editors.ForEach(editor => editor.Refresh());
        Refresh();
    }

    private void Select(PresetEditor? editor)
    {
        if (Selected != editor)
        {
            Selected = editor;
            _isDeleteRequested = false;
            Refresh();
        }
    }

    private void AddNew(Preset content)
    {
        var editor = CreateEditor(null, content);
        _editors.Add(editor);

        // Otherwise, the new preset could be invisible.
        Filter = "";
        Select(editor);
    }

    private void ShowDeleteWarning(bool isVisible)
    {
        _isDeleteRequested = isVisible;
        RaiseAllChanged();
    }

    private void Delete()
    {
        if (IsDeleteWarningVisible && Selected is { Original: { } preset } editor)
        {
            SelectNeighbor(editor);
            _presets.Remove(preset);
        }
    }

    private void Discard()
    {
        if (Selected is { Original: null } editor)
        {
            SelectNeighbor(editor);
            _editors.Remove(editor);
        }
        else
        {
            Selected?.Discard();
        }

        Refresh();
    }

    /// <summary>Selects the preset below the one that is about to disappear, or above it if it is the last one.</summary>
    private void SelectNeighbor(PresetEditor editor)
    {
        var index = Items.IndexOf(editor);
        Select(index < 0 ? null : Items.ElementAtOrDefault(index + 1) ?? Items.ElementAtOrDefault(index - 1));
    }

    private void Use()
    {
        if (CanUse && Selected is { Original: { } preset } editor)
        {
            SlotsDialog.Open(preset, editor.Fields);
        }
    }

    private void Refresh()
    {
        var items = _editors
            .Where(editor => Contains(editor.Title, Filter.Trim()))
            .OrderBy(editor => editor.Original is not null)
            .ThenBy(editor => editor.Title, PresetService.GetNameOrder(_localizer.Culture))
            .ToArray();

        // The list forgets its selection if the selected item moves or disappears, so it has to be told again.
        if (Items.Synchronize(items))
        {
            _isSelectionHidden = true;
            RaiseChanged(nameof(SelectedItem));
            _isSelectionHidden = false;
        }

        RaiseAllChanged();
    }

    private bool Contains(string name, string text)
    {
        return _localizer.Culture.CompareInfo.IndexOf(name, text, CompareOptions.IgnoreCase) >= 0;
    }

    #endregion
}
