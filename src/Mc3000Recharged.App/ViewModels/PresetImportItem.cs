using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A preset from a file that can be imported, and what the user wants to do with it.</summary>
internal sealed class PresetImportItem : ObservableObject
{
    #region Constants

    private const string LineSeparator = "\n";

    #endregion

    #region Fields

    private readonly Localizer _localizer;
    private readonly Preset? _existing;
    private readonly bool _isKnown;
    private readonly bool _hasUnsavedChanges;
    private readonly Action _changed;

    #endregion

    #region Properties

    public string Name => Preset.Name;

    public string Summary => Summarize(Preset);

    /// <summary>False if the same preset exists already, so that there is nothing to do.</summary>
    public bool CanSelect => !_isKnown;

    public bool IsSelected
    {
        get;
        set
        {
            if (CanSelect && field != value)
            {
                field = value;
                _changed();
            }
        }
    }

    /// <summary>True if the user has to decide what happens to the existing preset with the same name.</summary>
    public bool HasChoice => IsSelected && _existing is not null;

    /// <summary>Keeping both comes first and is selected at the beginning, because nothing gets lost.</summary>
    public IReadOnlyList<SettingOption> Options { get; }

    public SettingOption? SelectedOption
    {
        get;
        set
        {
            // Null only means that the combo box disappears.
            if (value is not null && field != value)
            {
                field = value;
                _changed();
            }
        }
    }

    /// <summary>What happens with the names. Null if there is nothing special.</summary>
    public string? Hint
    {
        get
        {
            if (_isKnown)
            {
                return _localizer[TextKey.ImportKnown];
            }

            if (Replaced is { } preset)
            {
                var text = _localizer.Format(TextKey.ImportReplaces, Summarize(preset));

                return _hasUnsavedChanges ? text + LineSeparator + _localizer[TextKey.ImportLosesChanges] : text;
            }

            return IsSelected && NewName != Name ? _localizer.Format(TextKey.ImportRenamed, NewName) : null;
        }
    }

    internal Preset Preset { get; }

    /// <summary>The existing preset that the user wants to replace. Null to add a new one.</summary>
    internal Preset? Replaced => HasChoice && SelectedOption == Options[1] ? _existing : null;

    /// <summary>The name after the import. It has a number if the other one is already used.</summary>
    internal string NewName { get; private set; }

    #endregion

    #region Constructors

    /// <param name="preset">The preset from the file.</param>
    /// <param name="existing">The preset that could be replaced. Null if the name is new.</param>
    /// <param name="isKnown">True if there is the same preset already.</param>
    /// <param name="hasUnsavedChanges">True if the user would lose changes to the existing preset.</param>
    /// <param name="localizer">Supplies the texts.</param>
    /// <param name="changed">Called after the user has changed anything.</param>
    internal PresetImportItem(Preset preset, Preset? existing, bool isKnown, bool hasUnsavedChanges, Localizer localizer, Action changed)
    {
        _localizer = localizer;
        _existing = existing;
        _isKnown = isKnown;
        _hasUnsavedChanges = hasUnsavedChanges;
        _changed = () => { };
        Preset = preset;
        NewName = preset.Name;
        Options = [CreateOption(TextKey.KeepBoth), CreateOption(TextKey.ReplacePreset)];
        SelectedOption = Options[0];
        IsSelected = !isKnown;
        _changed = changed;
    }

    #endregion

    #region Internal Methods

    internal void Refresh(string newName)
    {
        NewName = newName;

        foreach (var option in Options)
        {
            option.Refresh();
        }

        RaiseAllChanged();
    }

    #endregion

    #region Private Methods

    /// <summary>With the capacity, because presets with the same name often differ only in it.</summary>
    private string Summarize(Preset preset)
    {
        var text = _localizer.Summarize(preset.Settings);

        return preset.NominalCapacityMah == 0
            ? text
            : $"{text}, {_localizer.DescribeValue(preset.NominalCapacityMah, SlotSetting.CapacityLimit.GetFormat(preset.Settings.TemperatureUnit))}";
    }

    private SettingOption CreateOption(TextKey text) => new((int)text, () => _localizer[text], () => _localizer[text]);

    #endregion
}
