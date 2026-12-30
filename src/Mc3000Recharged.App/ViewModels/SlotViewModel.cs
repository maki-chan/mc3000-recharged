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
    private readonly AbortTracker _abort = new();
    private readonly Localizer _localizer;
    private LiveData? _data;

    #endregion

    #region Events

    internal event EventHandler? SelectionChanged;

    /// <summary>Raised if the mouse has entered or left the card of this slot.</summary>
    internal event EventHandler? PointedAtChanged;

    /// <summary>Raised if the user wants to see the large chart of this slot.</summary>
    internal event EventHandler? ChartRequested;

    #endregion

    #region Properties

    public string Name => _localizer.Format(TextKey.Slot, ChartSlot.Index + 1);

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

    /// <summary>The preset whose settings the slot has. Null if there is none, or if the settings are not known.</summary>
    public string? PresetName
    {
        get;
        internal set
        {
            if (field != value)
            {
                field = value;
                RaiseAllChanged();
            }
        }
    }

    /// <summary>The complete name for a tooltip, because the card may be too small for it.</summary>
    public string? PresetHint => PresetName is { } name ? _localizer.Format(TextKey.PresetOfSlot, name) : null;

    public string Voltage => Format(HasVoltage ? _data?.VoltageMv / MilliPerUnit : null, "F2");

    /// <summary>True if the voltage is probably the one from the end of the last program.</summary>
    public bool IsVoltageOld => _voltage.State == VoltageState.LastMeasured;

    /// <summary>True if the voltage is not shown like a current one.</summary>
    public bool IsVoltageMuted => _voltage.State != VoltageState.Live;

    public string Current => $"{Format(_data?.CurrentMa / MilliPerUnit, "F2")} A";

    public string Capacity => $"{Format(_data?.CapacityMah, "N0")} mAh";

    public string Temperature => $"{Format(ShownTemperature, "F1")} {TemperatureUnit.Symbol}";

    /// <summary>The charger measures the resistance only sometimes.</summary>
    public string Resistance => $"{Format(_data?.InternalResistanceMilliohm, "N0")} mΩ";

    public bool HasResistance => _data?.InternalResistanceMilliohm is not null;

    public string Energy => $"{Format(_data?.EnergyMwh / MilliPerUnit, "F2")} Wh";

    public string Power => $"{Format(_data?.PowerMw / MilliPerUnit, "F2")} W";

    public string RunTime => _data is { Elapsed: var elapsed }
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}")
        : NoValue;

    /// <summary>When and why the last program was aborted. Null if the slot runs again or if the user has hidden it.</summary>
    public string? AbortText => _abort.Last is { } abort
        ? _localizer.Format(TextKey.Aborted, abort.Time.LocalDateTime, _localizer.Format(abort.Error.Text, (byte)abort.Error))
        : null;

    /// <summary>Also contains the date, because the program may have run overnight.</summary>
    public string? AbortReason => _abort.Last is { } abort ? _localizer.Format(TextKey.AbortedReason, abort.Time.LocalDateTime) : null;

    public Command HideAbortCommand { get; }

    public Command OpenChartCommand { get; }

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

    /// <summary>The slot in a large chart.</summary>
    internal ChartSlot ChartSlot { get; }

    /// <summary>All readings since the start of the app, for the large charts.</summary>
    internal SlotHistory Readings => ChartSlot.History;

    /// <summary>True while the mouse is above the card of this slot.</summary>
    internal bool IsPointedAt
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                PointedAtChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    internal bool IsRunning => _data?.Status.IsWorking ?? false;

    /// <summary>True only if the latest answer says so. Without one, the slot may be running.</summary>
    internal bool IsStopped => !HasError && _data is { Status.IsWorking: false };

    /// <summary>True if there is no battery in the slot according to its latest answer.</summary>
    internal bool IsEmpty => !HasError && _data is { IsSlotEmpty: true };

    /// <summary>True if the slot reports an error in its latest answer.</summary>
    internal bool IsFaulty => !HasError && _data is { Status.IsError: true };

    /// <summary>True if the slot reports in its latest answer that the connection to its battery was interrupted.</summary>
    internal bool HasBatteryBreak => !HasError && _data is { Status: SlotStatus.BatteryBreak };

    /// <summary>What the slot is set to. Null before the first reading.</summary>
    internal (BatteryType Type, ChargeMode Mode, TemperatureUnit Unit)? Program => _data is { } data
        ? (data.BatteryType, data.Mode, data.TemperatureUnit)
        : null;

    /// <summary>The unit that the charger was set to at the last reading.</summary>
    internal TemperatureUnit TemperatureUnit => _data?.TemperatureUnit ?? TemperatureUnit.Celsius;

    private decimal? ShownTemperature => _data is { } data ? TemperatureUnit.FromCelsius(data.BatteryTemperatureC) : null;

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

    internal SlotViewModel(int slot, Localizer localizer, TimeRange timeRange, SlotHistory readings)
    {
        ChartSlot = new ChartSlot(slot, readings);
        _localizer = localizer;
        TimeRange = timeRange;
        HideAbortCommand = new Command(HideAbort);
        OpenChartCommand = new Command(() => ChartRequested?.Invoke(this, EventArgs.Empty));
    }

    #endregion

    #region Internal Methods

    internal void Update(SlotReading reading)
    {
        HasError = reading.Data is null;

        if (reading.Data is not { } data)
        {
            _abort.Interrupt();

            return;
        }

        _data = data;
        _voltage.Add(reading.Timestamp, data);
        _abort.Add(reading.Timestamp, data);
        Readings.Add(reading.Timestamp, data, _voltage.State);

        // The curve only shows voltages that are current.
        if (_voltage.State == VoltageState.Live && _history.Add(reading.Timestamp, data.VoltageMv))
        {
            Curve = _history.GetCurve(TimeRange.Duration);
        }

        RaiseAllChanged();
    }

    /// <summary>Called if the charger was connected or the connection was lost.</summary>
    internal void Interrupt()
    {
        _abort.Interrupt();
        Readings.Interrupt();
    }

    internal void Refresh() => RaiseAllChanged();

    #endregion

    #region Private Methods

    private void HideAbort()
    {
        _abort.Dismiss();
        RaiseAllChanged();
    }

    private string Format(decimal? value, string format) => value?.ToString(format, _localizer.Culture) ?? NoValue;

    #endregion
}
