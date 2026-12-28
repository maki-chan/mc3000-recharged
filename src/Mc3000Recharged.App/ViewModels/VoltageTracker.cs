using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// Finds out whether the reported voltage of a slot is current. If a program with a NiMH or similar battery is stopped with the key of its
/// slot, the charger keeps reporting the last voltage, even without a battery. If all slots are stopped at once, the voltage stays
/// current. The charger does not report which of both is the case, so only a change of the voltage shows it.
/// </summary>
internal sealed class VoltageTracker
{
    #region Fields

    /// <summary>Not at once, because a poor contact could switch off the LED for a moment.</summary>
    private static readonly TimeSpan EmptyAfter = TimeSpan.FromSeconds(2);

    /// <summary>The first reading in standby after the last program. Null while a program is running.</summary>
    private LiveData? _first;

    private DateTimeOffset? _ledOffSince;
    private bool _hasChanged;
    private bool _wasEmpty;

    #endregion

    #region Properties

    internal VoltageState State { get; private set; }

    #endregion

    #region Internal Methods

    internal void Add(DateTimeOffset time, LiveData data)
    {
        if (data.Status != SlotStatus.Standby)
        {
            _first = null;
            _ledOffSince = null;
            State = VoltageState.Live;

            return;
        }

        if (_first is null || !IsSameStandby(_first, data))
        {
            _first = data;
            _hasChanged = false;
            _wasEmpty = false;
        }

        _hasChanged |= data.VoltageMv != _first.VoltageMv;
        _ledOffSince = data.IsLedOn ? null : _ledOffSince ?? time;
        State = GetState(time, data);
        _wasEmpty |= State == VoltageState.NoBattery;
    }

    #endregion

    #region Private Methods

    /// <summary>
    /// False if a program has run in the meantime, or if the battery type was changed. The charger then reports another voltage,
    /// which does not mean that it is current.
    /// </summary>
    private static bool IsSameStandby(LiveData first, LiveData data)
    {
        return (first.BatteryType, first.Elapsed, first.CapacityMah) == (data.BatteryType, data.Elapsed, data.CapacityMah);
    }

    /// <summary>Known from firmware 1.27, but only checked with NiMH batteries.</summary>
    private static bool KeepsVoltage(BatteryType type)
    {
        return type is BatteryType.NiMh or BatteryType.NiCd or BatteryType.Eneloop or BatteryType.Ram;
    }

    private VoltageState GetState(DateTimeOffset time, LiveData data)
    {
        if (time - _ledOffSince >= EmptyAfter)
        {
            return VoltageState.NoBattery;
        }

        var hasRun = data.Elapsed > TimeSpan.Zero || data.CapacityMah > 0;

        if (!KeepsVoltage(data.BatteryType) || !hasRun || _hasChanged)
        {
            return VoltageState.Live;
        }

        return _wasEmpty ? VoltageState.Unknown : VoltageState.LastMeasured;
    }

    #endregion
}
