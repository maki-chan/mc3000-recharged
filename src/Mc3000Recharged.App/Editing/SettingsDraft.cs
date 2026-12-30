using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Editing;

/// <summary>
/// The changes that the user has made to the settings of one or more slots, but not written yet. Settings that were not
/// changed keep their own value in each slot.
/// </summary>
internal sealed class SettingsDraft
{
    #region Fields

    private readonly SortedDictionary<int, SlotSettings> _originals = [];
    private readonly SortedDictionary<SlotSetting, int> _changes = [];

    #endregion

    #region Properties

    /// <summary>The settings in the charger, by the zero-based index of the slot.</summary>
    internal IReadOnlyDictionary<int, SlotSettings> Originals => _originals;

    /// <summary>The settings with all changes, in the order of the slots.</summary>
    internal IEnumerable<(int Slot, SlotSettings Settings)> Wanted => _originals.Select(slot => (slot.Key, Apply(slot.Value)));

    /// <summary>Also counts the voltages that change because of another battery type or mode.</summary>
    internal int ChangeCount => Enum.GetValues<SlotSetting>().Count(IsChanged);

    /// <summary>The unit in which the user sees and enters the cut-off temperature.</summary>
    internal TemperatureUnit TemperatureUnit { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>
    /// Replaces the settings of the slots, but keeps the changes, which then apply to the new ones. They are dropped if the
    /// temperature unit is another one now, because the charger resets all slots then, so they were meant for other settings.
    /// </summary>
    internal void Load(IReadOnlyDictionary<int, SlotSettings> originals)
    {
        var unit = originals.Values.FirstOrDefault()?.TemperatureUnit ?? TemperatureUnit;

        if (unit != TemperatureUnit)
        {
            _changes.Clear();
            TemperatureUnit = unit;
        }

        _originals.Clear();

        foreach (var (slot, settings) in originals)
        {
            _originals.Add(slot, settings);
        }
    }

    internal void Discard() => _changes.Clear();

    /// <summary>Goes back to the value in the charger.</summary>
    internal void Reset(SlotSetting setting) => _changes.Remove(setting);

    /// <summary>Changes a setting in all slots.</summary>
    internal void Change(SlotSetting setting, int value)
    {
        var limitsBefore = GetVoltageLimits();
        _changes.Remove(setting);

        if (_originals.Values.Any(settings => Apply(settings).Get(setting) != value))
        {
            _changes[setting] = value;
        }

        // The code for storage means break-in for other battery types, which nobody has chosen.
        if (setting is SlotSetting.BatteryType && _changes.GetValueOrDefault(SlotSetting.Mode) == (int)ChargeMode.StorageOrBreakIn)
        {
            _changes.Remove(SlotSetting.Mode);
        }

        // An entered voltage belongs to the old battery type or mode. The default of the new one is safer.
        if (setting is SlotSetting.BatteryType or SlotSetting.Mode && !GetVoltageLimits().SequenceEqual(limitsBefore))
        {
            _changes.Remove(SlotSetting.ChargeEndVoltage);
            _changes.Remove(SlotSetting.DischargeEndVoltage);
            _changes.Remove(SlotSetting.RestartVoltage);
        }
    }

    /// <summary>Changes all settings in all slots to these ones, and drops all other changes.</summary>
    /// <param name="settings">Can have another temperature unit than the slots.</param>
    internal void ChangeAll(SlotSettings settings)
    {
        var converted = settings.ConvertTo(TemperatureUnit);
        _changes.Clear();

        // The battery type and the mode come first. The voltages that they reset are changed afterwards.
        foreach (var setting in Enum.GetValues<SlotSetting>())
        {
            Change(setting, converted.Get(setting));
        }
    }

    /// <summary>
    /// Returns the settings with all changes. A temperature is left out if it was entered in another unit, which only happens if the
    /// unit of the charger was changed while the settings of the slots were being read.
    /// </summary>
    internal SlotSettings Apply(SlotSettings original)
    {
        return _changes
            .Where(change => change.Key != SlotSetting.CutOffTemperature || original.TemperatureUnit == TemperatureUnit)
            .Aggregate(original, (settings, change) => settings.With(change.Key, change.Value));
    }

    /// <summary>Returns null if the value is not the same in all slots.</summary>
    internal int? GetCommonValue(SlotSetting setting)
    {
        var values = Wanted.Select(slot => slot.Settings.Get(setting)).Distinct().Take(2).ToArray();

        return values.Length == 1 ? values[0] : null;
    }

    internal bool IsChanged(SlotSetting setting)
    {
        return _originals.Values.Any(original => Apply(original).Get(setting) != original.Get(setting));
    }

    #endregion

    #region Private Methods

    private AllowedRange?[] GetVoltageLimits()
    {
        SlotSetting[] voltages = [SlotSetting.ChargeEndVoltage, SlotSetting.DischargeEndVoltage, SlotSetting.RestartVoltage];

        return [.. Wanted.SelectMany(slot => voltages.Select(voltage => slot.Settings.GetRange(voltage)))];
    }

    #endregion
}
