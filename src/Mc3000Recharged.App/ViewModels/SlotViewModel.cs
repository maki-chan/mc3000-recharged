using System.Globalization;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The latest measurement of one slot as text, and the curve of its voltage.</summary>
internal sealed class SlotViewModel : ObservableObject
{
    #region Constants

    private const string NoValue = "–";
    private const decimal MilliPerUnit = 1000;

    #endregion

    #region Fields

    private readonly VoltageHistory _history = new();
    private readonly VoltageTracker _voltage = new();
    private readonly Localizer _localizer;
    private readonly int _slot;
    private LiveData? _data;

    #endregion

    #region Events

    internal event EventHandler? SelectionChanged;

    #endregion

    #region Properties

    public string Name => _localizer.Format(TextKey.Slot, _slot + 1);

    public StatusKind Kind => _data?.Status.Kind ?? StatusKind.Idle;

    public string Status
    {
        get
        {
            if (_data is not { } data)
            {
                return _localizer[TextKey.StatusWaiting];
            }

            return _voltage.State == VoltageState.NoBattery
                ? _localizer[TextKey.StatusNoBattery]
                : _localizer.Format(data.Status.Text, (byte)data.Status);
        }
    }

    public string Battery => _data?.BatteryType.DisplayName ?? NoValue;

    public string Voltage => Format(HasVoltage ? _data?.VoltageMv / MilliPerUnit : null, "F2");

    /// <summary>True if the voltage is probably the one from the end of the last program.</summary>
    public bool IsVoltageOld => _voltage.State == VoltageState.LastMeasured;

    /// <summary>True if the voltage is not shown like a current one.</summary>
    public bool IsVoltageMuted => _voltage.State != VoltageState.Live;

    public string Current => $"{Format(_data?.CurrentMa / MilliPerUnit, "F2")} A";

    public string Capacity => $"{Format(_data?.CapacityMah, "N0")} mAh";

    public string Temperature => $"{Format(_data?.BatteryTemperatureC, "F1")} °C";

    /// <summary>The charger measures the resistance only sometimes.</summary>
    public string Resistance => $"{Format(_data?.InternalResistanceMilliohm, "N0")} mΩ";

    public bool HasResistance => _data?.InternalResistanceMilliohm is not null;

    public string RunTime => _data is { Elapsed: var elapsed }
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}")
        : NoValue;

    /// <summary>True if the sidebar shows the settings of this slot.</summary>
    public bool IsSelected
    {
        get;
        set
        {
            if (field != value)
            {
                Set(ref field, value);
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Null until there are enough values.</summary>
    public VoltageCurve? Curve { get; private set; }

    internal bool IsRunning => _data?.Status.IsWorking ?? false;

    /// <summary>True only if the latest answer says so. Without one, the slot may be running.</summary>
    internal bool IsStopped => !HasError && _data is { Status.IsWorking: false };

    /// <summary>True if there is no battery in the slot according to its latest answer.</summary>
    internal bool IsEmpty => !HasError && _data is { IsSlotEmpty: true };

    /// <summary>True if the slot reports an error in its latest answer.</summary>
    internal bool IsFaulty => !HasError && _data is { Status.IsError: true };

    /// <summary>The battery type and the mode that the slot is set to. Null before the first reading.</summary>
    internal (BatteryType Type, ChargeMode Mode)? Program => _data is { } data ? (data.BatteryType, data.Mode) : null;

    private bool HasVoltage => _voltage.State is VoltageState.Live or VoltageState.LastMeasured;

    /// <summary>The latest known temperature of the charger itself.</summary>
    internal decimal? ChargerTemperatureC => _data?.ChargerTemperatureC;

    /// <summary>True if the latest answer is missing or damaged, so that the values are older.</summary>
    internal bool HasError { get; private set; }

    internal TimeRange TimeRange
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Curve = _history.GetCurve(value.Duration);
            }
        }
    }

    #endregion

    #region Constructors

    internal SlotViewModel(int slot, Localizer localizer, TimeRange timeRange)
    {
        _slot = slot;
        _localizer = localizer;
        TimeRange = timeRange;
    }

    #endregion

    #region Internal Methods

    internal void Update(SlotReading reading)
    {
        HasError = reading.Data is null;

        if (reading.Data is not { } data)
        {
            return;
        }

        _data = data;
        _voltage.Add(reading.Timestamp, data);

        // The curve only shows voltages that are current.
        if (_voltage.State == VoltageState.Live && _history.Add(reading.Timestamp, data.VoltageMv))
        {
            Curve = _history.GetCurve(TimeRange.Duration);
        }

        RaiseAllChanged();
    }

    internal void Refresh() => RaiseAllChanged();

    #endregion

    #region Private Methods

    private string Format(decimal? value, string format) => value?.ToString(format, _localizer.Culture) ?? NoValue;

    #endregion
}
