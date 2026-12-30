using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A preset from a file that cannot be imported, and the first reason for it.</summary>
internal sealed class RejectedPresetItem(RejectedPreset rejected, Localizer localizer) : ObservableObject
{
    #region Constants

    private const string Ellipsis = "…";

    #endregion

    #region Properties

    /// <summary>The name from the file, which can be anything, so it is made fit for one line.</summary>
    public string Name
    {
        get
        {
            var name = string.Concat((rejected.Name ?? "").Select(character => char.IsControl(character) ? ' ' : character)).Trim();

            if (name.Length == 0)
            {
                return localizer[TextKey.PresetWithoutName];
            }

            return name.Length <= Preset.MaximumNameLength ? name : name[..Preset.MaximumNameLength] + Ellipsis;
        }
    }

    public string Reason
    {
        get
        {
            if (rejected.Preset is not { Settings: var settings } preset)
            {
                return localizer[TextKey.RejectedUnreadable];
            }

            if (!preset.HasAllowedName)
            {
                return localizer.Format(TextKey.RejectedName, Preset.MaximumNameLength);
            }

            if (!Enum.IsDefined(settings.BatteryType) || !HasKnownOptions(settings))
            {
                return localizer[TextKey.RejectedUnreadable];
            }

            return SettingsValidator.IsWritable(settings.BatteryType)
                ? DescribeValue(settings) ?? localizer[TextKey.RejectedValues]
                : localizer.Format(TextKey.RejectedBattery, settings.BatteryType.DisplayName);
        }
    }

    #endregion

    #region Internal Methods

    internal void Refresh() => RaiseAllChanged();

    #endregion

    #region Private Methods

    private static bool HasKnownOptions(SlotSettings settings)
    {
        return Enum.IsDefined(settings.Mode)
            && Enum.IsDefined(settings.CycleMode)
            && Enum.IsDefined(settings.TrickleTime)
            && Enum.IsDefined(settings.TemperatureUnit);
    }

    /// <summary>Returns the first value that is not allowed, and which ones are.</summary>
    private string? DescribeValue(SlotSettings settings)
    {
        foreach (var setting in Enum.GetValues<SlotSetting>())
        {
            var value = settings.Get(setting);

            if (settings.GetRange(setting) is not { } range || (range.Includes(value) && value % range.Step == 0))
            {
                continue;
            }

            var format = setting.GetFormat(settings.TemperatureUnit);
            var allowed = range.Includes(value)
                ? localizer.DescribeSteps(range, format)
                : localizer.Format(TextKey.AllowedValues, localizer.DescribeRange(range, format));

            return localizer.Format(TextKey.RejectedValue, localizer[setting.Text], localizer.DescribeValue(value, format), allowed);
        }

        return null;
    }

    #endregion
}
