using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The dialog that asks for the name of a new preset. The settings come from the sidebar.</summary>
internal sealed class SavePresetViewModel : ObservableObject
{
    #region Fields

    private readonly PresetService _presets;
    private readonly Localizer _localizer;
    private SlotSettings? _settings;

    #endregion

    #region Properties

    public bool IsOpen => _settings is not null;

    public string Summary => _settings is { } settings ? _localizer.Summarize(settings) : "";

    public string Name
    {
        get;
        set
        {
            // A text box can report null for an empty text.
            field = (string?)value ?? "";
            RaiseAllChanged();
        }
    } = "";

    /// <summary>What is wrong with the name. Null if it can be used, or if there is none yet.</summary>
    public string? Error => _presets.CheckName(Name) is { } key and not TextKey.PresetNameMissing ? _localizer[key] : null;

    public bool CanSave => IsOpen && _presets.CheckName(Name) is null;

    public Command SaveCommand { get; }

    public Command CloseCommand { get; }

    #endregion

    #region Constructors

    internal SavePresetViewModel(PresetService presets, Localizer localizer)
    {
        _presets = presets;
        _localizer = localizer;
        SaveCommand = new Command(Save);
        CloseCommand = new Command(Close);
        localizer.LanguageChanged += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Internal Methods

    /// <param name="settings">Have to be allowed for the charger.</param>
    internal void Open(SlotSettings settings)
    {
        _settings = settings;
        Name = "";
    }

    #endregion

    #region Private Methods

    private void Save()
    {
        if (CanSave && _settings is { } settings)
        {
            _presets.Add(new Preset(Name.Trim(), 0, settings));
            Close();
        }
    }

    private void Close()
    {
        _settings = null;
        RaiseAllChanged();
    }

    #endregion
}
