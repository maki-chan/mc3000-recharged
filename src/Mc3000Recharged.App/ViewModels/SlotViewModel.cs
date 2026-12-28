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

    public string Status => _data is { } data ? _localizer.Format(data.Status.Text, (byte)data.Status) : _localizer[TextKey.StatusWaiting];

    public string Battery => _data?.BatteryType.DisplayName ?? NoValue;

    public string Voltage => Format(_data?.VoltageMv / MilliPerUnit, "F2");

    public string Current => $"{Format(_data?.CurrentMa / MilliPerUnit, "F2")} A";

    public string Capacity => $"{Format(_data?.CapacityMah, "N0")} mAh";

    public string Temperature => $"{Format(_data?.BatteryTemperatureC, "F1")} °C";

    /// <summary>The charger measures the resistance only sometimes. It is assumed that 0 means that there is no value.</summary>
    public string Resistance => $"{Format(HasResistance ? _data?.InternalResistanceMilliohm : null, "N0")} mΩ";

    public bool HasResistance => _data is { InternalResistanceMilliohm: > 0 };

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

    /// <summary>The battery type and the mode that the slot is set to. Null before the first reading.</summary>
    internal (BatteryType Type, ChargeMode Mode)? Program => _data is { } data ? (data.BatteryType, data.Mode) : null;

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

        if (_history.Add(reading.Timestamp, data.VoltageMv))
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
