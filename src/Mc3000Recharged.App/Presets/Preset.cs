using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Presets;

/// <summary>A complete program for a slot that the user has saved under a name.</summary>
/// <param name="Name">Unique, no matter whether it has capital letters.</param>
/// <param name="NominalCapacityMah">Only shown to the user and never sent to the charger. 0 if it is unknown.</param>
/// <param name="Settings">Allowed for the charger, unless a file has just been read. The cut temperature is in the unit in which it was entered.</param>
internal sealed record Preset(string Name, int NominalCapacityMah, SlotSettings Settings)
{
    #region Constants

    public const int MaximumNameLength = 60;

    /// <summary>The same as the highest capacity limit of the charger.</summary>
    internal const int MaximumNominalCapacityMah = BatteryLimits.MaximumCapacityMah;

    #endregion

    #region Properties

    internal bool HasAllowedName => Name.Length is > 0 and <= MaximumNameLength && !Name.Any(char.IsControl);

    /// <summary>False if the file was changed by hand, is damaged, or comes from an app with other limits. Such a preset is never used.</summary>
    internal bool IsAllowed => HasAllowedName
        && NominalCapacityMah is >= 0 and <= MaximumNominalCapacityMah
        && SettingsValidator.Validate(Settings).Count == 0;

    #endregion

    #region Internal Methods

    /// <summary>True if a slot has exactly these settings, even if the charger is set to another temperature unit.</summary>
    internal bool Matches(SlotSettings settings)
    {
        return Enum.IsDefined(settings.TemperatureUnit) && Settings.ConvertTo(settings.TemperatureUnit) == settings;
    }

    #endregion
}
